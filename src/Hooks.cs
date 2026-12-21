using System.Text.Json;

internal static class Hooks
{
    public static async Task<int> RunAsync(string client)
    {
        client = client.Trim().ToLowerInvariant();
        if (client is not ("codex" or "claude" or "grok"))
        {
            Console.Error.WriteLine($"unsupported hook client '{client}'");
            return 0;
        }

        string json;
        try
        {
            json = await Console.In.ReadToEndAsync();
        }
        catch
        {
            return 0;
        }

        if (string.IsNullOrWhiteSpace(json))
            return 0;

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch
        {
            return 0;
        }

        using (doc)
        {
            var root = doc.RootElement;
            var ev = Translate(client, root);
            if (ev is null)
                return 0;

            Protocol.FillMissing(ev, "hook:" + client);
            if (string.IsNullOrWhiteSpace(ev.SessionId))
                return 0;
            var problem = Protocol.Validate(ev, filling: false);
            if (problem is not null)
                return 0;
            Protocol.Sanitize(ev);
            var store = new BoardStore();
            store.TryWriteEvent(ev, out _);
            store.AssignSlot(ev.SessionId);
            BindBoardReceipt(store, ev.SessionId, root);
        }

        return 0;
    }

    static BoardEvent? Translate(string client, JsonElement root)
    {
        var eventName = Str(root, "hook_event_name") ?? Str(root, "hookEventName") ?? "";
        var sessionId = SessionId(client, root);
        if (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(eventName))
            return null;

        var data = new BoardEventData
        {
            Client = client,
            Cwd = Str(root, "cwd"),
            TurnId = Str(root, "turn_id") ?? Str(root, "turnId") ?? Str(root, "prompt_id") ?? Str(root, "promptId"),
            ToolName = Str(root, "tool_name") ?? Str(root, "toolName"),
            ToolUseId = Str(root, "tool_use_id") ?? Str(root, "toolUseId"),
            AgentId = Str(root, "agent_id") ?? Str(root, "agentId") ?? Str(root, "subagent_id"),
            AgentType = Str(root, "agent_type") ?? Str(root, "agentType"),
            ParentSessionId = Str(root, "parent_session_id") ?? Str(root, "parentSessionId"),
            NotificationType = Str(root, "notification_type") ?? Str(root, "notificationType"),
            Message = Str(root, "message")
        };

        if (Replay.IsQuestionTool(data.ToolName) && root.TryGetProperty("tool_input", out var input))
            data.Question = FirstQuestion(input);

        if (!string.IsNullOrWhiteSpace(data.AgentId) && data.AgentId != sessionId)
        {
            data.ParentSessionId ??= sessionId;
            sessionId = data.AgentId;
        }

        var kind = eventName switch
        {
            "SessionStart" => "session.started",
            "SessionEnd" => "session.ended",
            "UserPromptSubmit" => "turn.started",
            "Stop" => "turn.ended",
            "StopFailure" => "task.failed",
            "PreToolUse" => "tool.started",
            "PostToolUse" => "tool.finished",
            "PostToolUseFailure" or "PermissionDenied" => "tool.failed",
            "PermissionRequest" => "permission.pending",
            "Notification" => "notification",
            "SubagentStart" => "subagent.started",
            "SubagentStop" or "SubagentEnd" => "subagent.stopped",
            _ => null
        };

        if (kind is null)
            return null;

        if (client == "codex" && kind == "permission.pending")
            data.AutoReview = CodexTurnSettings.AutoReview(Str(root, "transcript_path"), data.TurnId);

        if (kind == "notification" && string.IsNullOrWhiteSpace(data.Message))
            data.Message = data.NotificationType ?? "Notification";

        return new BoardEvent
        {
            SessionId = sessionId,
            Kind = kind,
            Data = data,
            Via = "hook:" + client
        };
    }

    static string? SessionId(string client, JsonElement root)
    {
        if (client == "codex")
        {
            return Str(root, "thread_id") ?? Str(root, "threadId") ?? Str(root, "session_id") ?? Str(root, "sessionId")
                ?? Str(root, "conversation_id") ?? Str(root, "conversationId");
        }

        if (client == "claude")
            return Str(root, "session_id") ?? Str(root, "sessionId");

        var grok = Str(root, "sessionId") ?? Str(root, "session_id");
        if (!string.IsNullOrWhiteSpace(grok))
            return grok;

        return ReceiptSession(root);
    }

    static void BindBoardReceipt(BoardStore store, string sessionId, JsonElement root)
    {
        var tool = Str(root, "tool_name") ?? Str(root, "toolName") ?? "";
        if (!IsBoardTool(tool))
            return;

        var receipt = ToolResponseText(root);
        if (string.IsNullOrWhiteSpace(receipt))
            return;

        foreach (var token in receipt.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var id = TextSafe.Id(token);
            if (id.Length < 8)
                continue;
            if (EventExists(store, id))
                store.BindEvent(id, sessionId);
        }
    }

    static bool IsBoardTool(string name) =>
        name.Contains("check_in", StringComparison.Ordinal)
        || name.Contains("update_status", StringComparison.Ordinal)
        || name.Contains("set_progress", StringComparison.Ordinal)
        || name.Contains("request_attention", StringComparison.Ordinal)
        || name.Contains("complete", StringComparison.Ordinal)
        || name.Contains("check_out", StringComparison.Ordinal);

    // Events live as NDJSON lines, one file per session: look for the event id in any line.
    static bool EventExists(BoardStore store, string eventId)
    {
        if (!Directory.Exists(store.EventsDir))
            return false;
        var needle = "\"eventId\":\"" + eventId + "\"";
        foreach (var path in Directory.EnumerateFiles(store.EventsDir, "*.ndjson", SearchOption.TopDirectoryOnly))
        {
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream);
                while (reader.ReadLine() is { } line)
                {
                    if (line.Contains(needle, StringComparison.Ordinal))
                        return true;
                }
            }
            catch (IOException)
            {
            }
        }

        return false;
    }

    static string? ToolResponseText(JsonElement root)
    {
        foreach (var name in new[] { "tool_response", "toolResponse", "toolResult", "tool_result", "tool_output", "result_json" })
        {
            if (!root.TryGetProperty(name, out var value))
                continue;
            var text = Flatten(value);
            if (!string.IsNullOrWhiteSpace(text))
                return text;
        }

        return null;
    }

    static string? Flatten(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Object => FlattenObject(value),
        JsonValueKind.Array => string.Join(" ", value.EnumerateArray().Select(Flatten).Where(s => !string.IsNullOrWhiteSpace(s))),
        _ => value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : value.GetRawText()
    };

    static string? FlattenObject(JsonElement value)
    {
        if (value.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
            return text.GetString();
        if (value.TryGetProperty("content", out var content))
            return Flatten(content);
        return value.GetRawText();
    }

    static string? ReceiptSession(JsonElement root)
    {
        if (root.TryGetProperty("toolInput", out var input) || root.TryGetProperty("tool_input", out input))
        {
            var text = input.ValueKind == JsonValueKind.String ? input.GetString() : input.GetRawText();
            if (!string.IsNullOrWhiteSpace(text))
            {
                var marker = "board-session:";
                var idx = text.IndexOf(marker, StringComparison.Ordinal);
                if (idx >= 0)
                {
                    var rest = text[(idx + marker.Length)..];
                    var id = new string(rest.TakeWhile(c => char.IsLetterOrDigit(c) || c is '-' or '_').ToArray());
                    if (!string.IsNullOrWhiteSpace(id))
                        return id;
                }
            }
        }

        return Environment.GetEnvironmentVariable("BOARD_SESSION_ID");
    }

    // The first "question" text anywhere in a question tool's input, for example questions[0].question.
    static string? FirstQuestion(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            if (Str(value, "question") is { Length: > 0 } text)
                return text;
            foreach (var property in value.EnumerateObject())
            {
                if (FirstQuestion(property.Value) is { } found)
                    return found;
            }
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
            {
                if (FirstQuestion(item) is { } found)
                    return found;
            }
        }

        return null;
    }

    static string? Str(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var value))
            return null;
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
    }
}
