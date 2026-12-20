using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

internal static class Coach
{
    public const string DefaultUrl = "http://127.0.0.1:11434/v1";
    public const string DefaultModel = "gpt-oss:120b";

    const string DefaultQuestion =
        "Look at my board now. Tell me the one or two most useful things to do next, and teach me the keys for them.";

    public const string Guide = """
        Agent Board shows the status of local AI coding agents (Grok, Claude Code, Codex) in one terminal.
        Board never types into an agent pane. The operator answers in the agent's own pane.

        Open the dashboard with `board`. With redirected input or output, `board` prints a plain snapshot.

        States on a card:
          ! BLOCKED, QUESTION, APPROVAL, FAILED: the agent needs the operator.
          ● WORKING: the agent is busy.
          ✓ READY: the agent finished. After five minutes, READY becomes IDLE.
          · EMPTY: no session in this slot.
        The header counts sessions that need you, that work, and that are ready.

        Slots:
          There are 12 slots. A live session keeps its slot. An ended session frees its slot.
          Select a slot with 1-9, 0 for 10, - for 11, and = for 12.
          A thirteenth live session waits in OVERFLOW.

        Dashboard keys:
          Arrows and slot keys select a card. Enter opens Details. Esc closes Details or help.
          J, Space, or a mouse click jumps to the agent's Ghostty pane.
          L links the selected session to a Ghostty pane and keeps focus on Board.
          P places or swaps the selected session into another slot.
          D defrags: it packs live sessions into the first slots.
          V switches cards and list. M switches stable (fixed slots) and missions (sorted by need).
          ? or F1 opens help. Q quits.

        Commands:
          board list [--json] [--all]     Print live sessions, or every stored session.
          board jump <slot>               Focus the pane for a slot.
          board defrag                    Pack live sessions into the first slots.
          board setup <client> [--apply]  Preview or apply hooks and MCP for grok, claude, or codex.
          board run -- <command>          Start an agent with a fresh BOARD_SESSION_ID.
          board emit                      Send one JSON event from a script.
          board mcp                       Serve the six reporting tools to an agent.
          board coach [question]          Ask the local model coach about Board.

        Reporting:
          Agents report through hooks (automatic after `board setup`), the MCP tools
          (check_in, update_status, set_progress, request_attention, complete, check_out), or `board emit`.
          Hooks cannot know the exact task or question. An agent that calls request_attention
          shows its exact question on the card.

        Tips:
          Do not run the dashboard under `dotnet watch`: watch reads keys too, so Board misses some keys.
          Set BOARD_HOME to an absolute path to try Board with an isolated store.
        """;

    public static async Task<int> RunAsync(string[] args)
    {
        var showPrompt = args.Contains("--prompt");
        var offline = args.Contains("--offline");
        var question = string.Join(' ', args.Where(a => a is not "--prompt" and not "--offline")).Trim();
        if (question.Length == 0)
            question = DefaultQuestion;

        if (offline)
        {
            Console.WriteLine(Guide);
            return 0;
        }

        var messages = BuildMessages(question, BoardContext());
        if (showPrompt)
        {
            foreach (var message in messages)
            {
                Console.WriteLine($"--- {message.Role}");
                Console.WriteLine(message.Content);
            }
            return 0;
        }

        var url = (Environment.GetEnvironmentVariable("BOARD_COACH_URL") ?? DefaultUrl).TrimEnd('/');
        var model = Environment.GetEnvironmentVariable("BOARD_COACH_MODEL") ?? DefaultModel;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var baseUri) || baseUri.Scheme is not ("http" or "https"))
        {
            Console.Error.WriteLine($"BOARD_COACH_URL is not an http URL: {url}");
            return 1;
        }

        if (!IsLoopback(baseUri) && Environment.GetEnvironmentVariable("BOARD_COACH_ALLOW_REMOTE") != "1")
        {
            Console.Error.WriteLine($"board coach sends board state only to this computer, and {baseUri.Host} is not a loopback address.");
            Console.Error.WriteLine("Set BOARD_COACH_ALLOW_REMOTE=1 to allow it.");
            return 1;
        }

        try
        {
            await AskAsync(baseUri, model, messages, Console.Out);
            return 0;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or SocketException or CoachException)
        {
            Console.Error.WriteLine($"No answer from the local model at {url} ({model}): {ex.Message}");
            Console.Error.WriteLine("Start a model, for example: ollama serve, then ollama pull " + DefaultModel);
            Console.Error.WriteLine("Or set BOARD_COACH_URL and BOARD_COACH_MODEL (LM Studio: http://127.0.0.1:1234/v1).");
            Console.Error.WriteLine("The built-in guide follows.");
            Console.Error.WriteLine();
            Console.WriteLine(Guide);
            return 1;
        }
    }

    public static List<CoachMessage> BuildMessages(string question, string board) =>
    [
        new CoachMessage
        {
            Role = "system",
            Content = $"""
                You are the Agent Board coach. You teach one operator how to use Agent Board.
                Use only the guide and the board state below. If the guide does not answer the question, say so.
                Name exact keys and commands. Refer to cards by slot number.
                Answer in at most eight short lines of plain text, without tables.

                GUIDE
                {Guide}

                BOARD NOW
                {board}
                """
        },
        new CoachMessage { Role = "user", Content = question }
    ];

    static string BoardContext()
    {
        var snapshot = Snapshot.From(Replay.Build(new BoardStore()));
        var live = snapshot.Sessions.Where(s => s.State != "ended").OrderBy(s => s.Slot).ToList();
        if (live.Count == 0)
            return "The board is empty. No session reports now.";

        var text = new StringBuilder();
        foreach (var s in live)
        {
            var slot = s.Slot is >= 1 and <= 12 ? $"slot {s.Slot}" : "OVERFLOW";
            text.Append($"{slot}: {s.Label}, {s.Client ?? "agent"}, \"{s.Name}\"");
            var status = s.Message ?? s.Task;
            if (!string.IsNullOrWhiteSpace(status) && status != s.Name)
                text.Append($", status \"{status}\"");
            if (s.Progress is not null)
                text.Append($", progress {s.Progress.Current}{(s.Progress.Total is null ? "" : "/" + s.Progress.Total)} {s.Progress.Units}".TrimEnd());
            foreach (var r in s.Requests.Where(r => !r.Earlier))
                text.Append($", {(r.Blocking ? "blocking " : "")}question \"{r.Question}\"");
            if (s.Destination is null)
                text.Append(", no linked pane");
            text.AppendLine();
        }

        return text.ToString().TrimEnd();
    }

    public static async Task AskAsync(Uri baseUri, string model, List<CoachMessage> messages, TextWriter output)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        var body = JsonSerializer.Serialize(
            new CoachRequest { Model = model, Messages = messages, Stream = true },
            CoachJsonContext.Default.CoachRequest);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(baseUri.ToString().TrimEnd('/') + "/chat/completions"))
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        if (!response.IsSuccessStatusCode)
        {
            var detail = await response.Content.ReadAsStringAsync();
            throw new CoachException($"HTTP {(int)response.StatusCode} {Trim(detail)}");
        }

        var wrote = false;
        if (response.Content.Headers.ContentType?.MediaType != "text/event-stream")
        {
            var chunk = JsonSerializer.Deserialize(await response.Content.ReadAsStringAsync(), CoachJsonContext.Default.CoachChunk);
            var content = chunk?.Choices.FirstOrDefault()?.Message?.Content ?? chunk?.Choices.FirstOrDefault()?.Delta?.Content;
            if (string.IsNullOrEmpty(content))
                throw new CoachException("the model returned no text");
            output.WriteLine(content.TrimEnd());
            return;
        }

        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync());
        while (await reader.ReadLineAsync() is { } line)
        {
            if (!line.StartsWith("data:", StringComparison.Ordinal))
                continue;
            var data = line[5..].Trim();
            if (data == "[DONE]")
                break;
            CoachChunk? chunk;
            try
            {
                chunk = JsonSerializer.Deserialize(data, CoachJsonContext.Default.CoachChunk);
            }
            catch (JsonException)
            {
                continue;
            }

            var piece = chunk?.Choices.FirstOrDefault()?.Delta?.Content;
            if (string.IsNullOrEmpty(piece))
                continue;
            output.Write(piece);
            output.Flush();
            wrote = true;
        }

        if (!wrote)
            throw new CoachException("the model returned no text");
        output.WriteLine();
    }

    static bool IsLoopback(Uri uri)
    {
        if (uri.IsLoopback)
            return true;
        var host = uri.Host.Trim('[', ']');
        return IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address);
    }

    static string Trim(string text) => text.Length > 200 ? text[..200] + "…" : text;
}

internal sealed class CoachException(string message) : Exception(message);

internal sealed class CoachRequest
{
    [JsonPropertyName("model")] public string Model { get; set; } = "";
    [JsonPropertyName("messages")] public List<CoachMessage> Messages { get; set; } = [];
    [JsonPropertyName("stream")] public bool Stream { get; set; }
}

internal sealed class CoachMessage
{
    [JsonPropertyName("role")] public string Role { get; set; } = "";
    [JsonPropertyName("content")] public string Content { get; set; } = "";
}

internal sealed class CoachChunk
{
    [JsonPropertyName("choices")] public List<CoachChoice> Choices { get; set; } = [];
}

internal sealed class CoachChoice
{
    [JsonPropertyName("delta")] public CoachDelta? Delta { get; set; }
    [JsonPropertyName("message")] public CoachDelta? Message { get; set; }
}

internal sealed class CoachDelta
{
    [JsonPropertyName("content")] public string? Content { get; set; }
}

[JsonSerializable(typeof(CoachRequest))]
[JsonSerializable(typeof(CoachChunk))]
internal partial class CoachJsonContext : JsonSerializerContext;
