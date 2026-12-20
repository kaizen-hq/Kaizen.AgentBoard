using System.ComponentModel;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

internal static class McpHost
{
    public static string SessionId { get; private set; } = "";

    public static async Task<int> RunAsync(string[] args)
    {
        SessionId = ResolveSession(args);

        var builder = Host.CreateApplicationBuilder(args);
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Warning);
        builder.Services
            .AddMcpServer()
            .WithStdioServerTransport()
            .WithTools<BoardTools>();
        await builder.Build().RunAsync();
        return 0;
    }

    static string ResolveSession(string[] args)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--session" && !string.IsNullOrWhiteSpace(args[i + 1]))
                return args[i + 1];
        }

        var env = Environment.GetEnvironmentVariable("BOARD_SESSION_ID");
        if (!string.IsNullOrWhiteSpace(env))
            return env;
        return Guid.NewGuid().ToString("n");
    }
}

[McpServerToolType]
internal sealed class BoardTools
{
    [McpServerTool(Name = "check_in"), Description("Name the assignment for this session.")]
    public static string CheckIn(string task, RequestContext<CallToolRequestParams> context, string? name = null, string? project = null)
        => Write("check_in", new BoardEventData { Task = task, Name = name, Project = project, Client = "mcp" }, context);

    [McpServerTool(Name = "update_status"), Description("Report a milestone. Pass resolvedRequestId to resolve a question.")]
    public static string UpdateStatus(string message, RequestContext<CallToolRequestParams> context, string? resolvedRequestId = null)
        => Write("update_status", new BoardEventData { Message = message, ResolvedRequestId = resolvedRequestId }, context);

    [McpServerTool(Name = "set_progress"), Description("Report nonnegative progress and an optional total.")]
    public static string SetProgress(double current, RequestContext<CallToolRequestParams> context, double? total = null, string? units = null)
        => Write("set_progress", new BoardEventData { Current = current, Total = total, Units = units }, context);

    [McpServerTool(Name = "request_attention"), Description("Record a question. Returns immediately with a request ID.")]
    public static string RequestAttention(string question, RequestContext<CallToolRequestParams> context, bool blocking = true, string? recommendation = null)
        => Write("request_attention", new BoardEventData
        {
            Question = question,
            Blocking = blocking,
            Recommendation = recommendation
        }, context);

    [McpServerTool(Name = "complete"), Description("Report success or failure with a summary.")]
    public static string Complete(bool ok, string summary, RequestContext<CallToolRequestParams> context)
        => Write("complete", new BoardEventData { Ok = ok, Summary = summary }, context);

    [McpServerTool(Name = "check_out"), Description("Close the session.")]
    public static string CheckOut(RequestContext<CallToolRequestParams> context)
        => Write("check_out", new BoardEventData(), context);

    static string Write(string kind, BoardEventData data, RequestContext<CallToolRequestParams> context)
    {
        var ev = new BoardEvent
        {
            SessionId = SessionFromCall(context) ?? McpHost.SessionId,
            Kind = kind,
            Data = data,
            Via = "mcp"
        };
        Protocol.FillMissing(ev, "mcp");
        var problem = Protocol.Validate(ev, filling: false);
        if (problem is not null)
            throw new InvalidOperationException(problem);
        Protocol.Sanitize(ev);
        var store = new BoardStore();
        if (!store.TryWriteEvent(ev, out var error))
            throw new InvalidOperationException(error);
        store.AssignSlot(ev.SessionId);
        return kind == "request_attention"
            ? $"{ev.SessionId} {ev.EventId} {ev.Data.RequestId}"
            : $"{ev.SessionId} {ev.EventId}";
    }

    static string? SessionFromCall(RequestContext<CallToolRequestParams> context)
    {
        var meta = context.Params?.Meta;
        var fromMeta = MetaId(meta);
        if (!string.IsNullOrWhiteSpace(fromMeta))
            return fromMeta;

        if (context.JsonRpcRequest.Params is JsonObject obj)
        {
            fromMeta = MetaId(obj["_meta"] as JsonObject) ?? MetaId(obj);
            if (!string.IsNullOrWhiteSpace(fromMeta))
                return fromMeta;
        }

        return null;
    }

    static string? MetaId(JsonObject? meta)
    {
        if (meta is null)
            return null;
        foreach (var key in new[] { "threadId", "thread_id", "sessionId", "session_id", "conversationId", "conversation_id" })
        {
            if (meta[key] is JsonValue value && value.TryGetValue<string>(out var id) && !string.IsNullOrWhiteSpace(id))
                return id;
        }

        return null;
    }
}
