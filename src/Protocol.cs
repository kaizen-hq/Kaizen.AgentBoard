internal static class Protocol
{
    public const int Version = 1;

    public static readonly HashSet<string> Kinds = new(StringComparer.Ordinal)
    {
        "check_in",
        "update_status",
        "set_progress",
        "request_attention",
        "complete",
        "check_out",
        "session.started",
        "session.ended",
        "turn.started",
        "turn.ended",
        "task.completed",
        "task.failed",
        "tool.started",
        "tool.finished",
        "tool.failed",
        "permission.pending",
        "notification",
        "attention.resolved",
        "subagent.started",
        "subagent.stopped",
        "destination.registered"
    };

    public static string? Validate(BoardEvent ev, bool filling)
    {
        if (!filling && ev.V != Version)
            return $"unsupported protocol version {ev.V}";
        if (filling && ev.V != 0 && ev.V != Version)
            return $"unsupported protocol version {ev.V}";
        if (string.IsNullOrWhiteSpace(ev.Kind) || !Kinds.Contains(ev.Kind))
            return $"unsupported event type '{ev.Kind}'";
        if (!filling && string.IsNullOrWhiteSpace(ev.SessionId))
            return "sessionId is required";
        if (!filling && string.IsNullOrWhiteSpace(ev.EventId))
            return "eventId is required";

        var data = ev.Data;
        switch (ev.Kind)
        {
            case "check_in":
                if (string.IsNullOrWhiteSpace(data.Task) && string.IsNullOrWhiteSpace(data.Name))
                    return "check_in needs a task or name";
                break;
            case "set_progress":
                if (data.Current is null || data.Current < 0)
                    return "set_progress needs a nonnegative current value";
                if (data.Total is not null && (data.Total <= 0 || data.Total < data.Current))
                    return "set_progress total must be positive and at least current";
                break;
            case "request_attention":
                if (string.IsNullOrWhiteSpace(data.Question))
                    return "request_attention needs the exact question";
                break;
            case "complete":
                if (data.Ok is null)
                    return "complete needs ok true or false";
                break;
            case "attention.resolved":
                if (string.IsNullOrWhiteSpace(data.RequestId) && string.IsNullOrWhiteSpace(data.ResolvedRequestId))
                    return "attention.resolved needs a requestId";
                break;
        }

        return null;
    }

    public static void FillMissing(BoardEvent ev, string defaultVia)
    {
        ev.V = Version;
        if (string.IsNullOrWhiteSpace(ev.EventId))
            ev.EventId = Guid.NewGuid().ToString("n");
        if (ev.At == default)
            ev.At = DateTimeOffset.UtcNow;
        if (string.IsNullOrWhiteSpace(ev.Via))
            ev.Via = defaultVia;
        if (string.IsNullOrWhiteSpace(ev.SessionId))
            ev.SessionId = Environment.GetEnvironmentVariable("BOARD_SESSION_ID") ?? "";
        ev.Data ??= new BoardEventData();
        if (ev.Kind == "request_attention" && string.IsNullOrWhiteSpace(ev.Data.RequestId))
            ev.Data.RequestId = Guid.NewGuid().ToString("n");
        if (ev.Kind == "update_status" && string.IsNullOrWhiteSpace(ev.Data.ResolvedRequestId) == false
            && string.IsNullOrWhiteSpace(ev.Data.RequestId))
            ev.Data.RequestId = ev.Data.ResolvedRequestId;
    }

    public static BoardEvent Sanitize(BoardEvent ev)
    {
        ev.SessionId = TextSafe.Id(ev.SessionId);
        ev.EventId = TextSafe.Id(ev.EventId);
        ev.Via = TextSafe.Id(ev.Via);
        ev.Kind = TextSafe.Id(ev.Kind);
        var d = ev.Data;
        d.Name = TextSafe.Display(d.Name);
        d.Task = TextSafe.Display(d.Task);
        d.Project = TextSafe.Display(d.Project);
        d.Client = TextSafe.Display(d.Client);
        d.Message = TextSafe.Display(d.Message);
        d.Question = TextSafe.Display(d.Question);
        d.Recommendation = TextSafe.Display(d.Recommendation);
        d.RequestId = TextSafe.Id(d.RequestId);
        d.ResolvedRequestId = TextSafe.Id(d.ResolvedRequestId);
        d.Units = TextSafe.Display(d.Units);
        d.Summary = TextSafe.Display(d.Summary);
        d.TurnId = TextSafe.Id(d.TurnId);
        d.ToolName = TextSafe.Display(d.ToolName);
        d.ToolUseId = TextSafe.Id(d.ToolUseId);
        d.ParentSessionId = TextSafe.Id(d.ParentSessionId);
        d.AgentId = TextSafe.Id(d.AgentId);
        d.AgentType = TextSafe.Display(d.AgentType);
        d.NotificationType = TextSafe.Id(d.NotificationType);
        d.Cwd = TextSafe.Display(d.Cwd);
        return ev;
    }
}

internal static class TextSafe
{
    public static string Id(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "";
        var trimmed = value.Trim();
        return trimmed.Length <= 200 ? trimmed : trimmed[..200];
    }

    public static string? Display(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var chars = value.Trim().Where(c => !char.IsControl(c) || c is '\n' or '\t').ToArray();
        var text = new string(chars);
        return text.Length <= 500 ? text : text[..500];
    }
}
