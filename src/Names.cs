using System.Diagnostics;
using System.Text.Json;

internal static class SessionNames
{
    public static void Apply(SessionState session)
    {
        var title = session.Client switch
        {
            "grok" => GrokTitle(session.SessionId),
            "claude" => ClaudeTitle(session.SessionId),
            "codex" => CodexTitle(session.SessionId),
            _ => GrokTitle(session.SessionId) ?? ClaudeTitle(session.SessionId) ?? CodexTitle(session.SessionId)
        };

        if (!string.IsNullOrWhiteSpace(title))
            session.ConversationName = TextSafe.Display(title);
    }

    static string? GrokTitle(string sessionId)
    {
        var home = Home();
        var meta = Path.Combine(home, ".grok", "agent-host", "sessions", sessionId, "meta.json");
        var title = ReadJsonString(meta, "title");
        if (!string.IsNullOrWhiteSpace(title))
            return title;

        var sessions = Path.Combine(home, ".grok", "sessions");
        if (!Directory.Exists(sessions))
            return null;

        foreach (var dir in Directory.EnumerateDirectories(sessions))
        {
            var summary = Path.Combine(dir, sessionId, "summary.json");
            title = ReadJsonString(summary, "title") ?? ReadJsonString(summary, "summary");
            if (!string.IsNullOrWhiteSpace(title))
                return title;
        }

        return null;
    }

    static string? ClaudeTitle(string sessionId)
    {
        var dir = Path.Combine(Home(), ".claude", "sessions");
        if (!Directory.Exists(dir))
            return null;

        foreach (var file in Directory.EnumerateFiles(dir, "*.json"))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                var root = doc.RootElement;
                var id = Str(root, "sessionId") ?? Str(root, "session_id");
                if (!string.Equals(id, sessionId, StringComparison.Ordinal))
                    continue;
                return Str(root, "name") ?? Str(root, "title");
            }
            catch
            {
            }
        }

        return null;
    }

    static string? CodexTitle(string sessionId)
    {
        var path = Path.Combine(Home(), ".codex", "session_index.jsonl");
        if (!File.Exists(path))
            return null;

        // The index is append-only: a /rename adds a line for the same thread. Use the newest
        // entry by updated_at, and the later line when the times are equal or missing.
        string? name = null;
        var newest = DateTimeOffset.MinValue;
        try
        {
            foreach (var line in File.ReadLines(path))
            {
                if (string.IsNullOrWhiteSpace(line) || !line.Contains(sessionId, StringComparison.Ordinal))
                    continue;
                try
                {
                    using var doc = JsonDocument.Parse(line);
                    var root = doc.RootElement;
                    var id = Str(root, "id") ?? Str(root, "thread_id") ?? Str(root, "session_id");
                    if (!string.Equals(id, sessionId, StringComparison.Ordinal))
                        continue;
                    var title = Str(root, "thread_name") ?? Str(root, "title") ?? Str(root, "name");
                    if (string.IsNullOrWhiteSpace(title))
                        continue;
                    var at = DateTimeOffset.TryParse(Str(root, "updated_at"), out var parsed) ? parsed : DateTimeOffset.MinValue;
                    if (at >= newest)
                    {
                        newest = at;
                        name = title;
                    }
                }
                catch (JsonException)
                {
                }
            }
        }
        catch (IOException)
        {
        }

        return name;
    }

    static string? ReadJsonString(string path, string property)
    {
        try
        {
            if (!File.Exists(path))
                return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            return Str(doc.RootElement, property);
        }
        catch
        {
            return null;
        }
    }

    static string? Str(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var value))
            return null;
        return value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    internal static string Home()
    {
        var home = Environment.GetEnvironmentVariable("HOME");
        return string.IsNullOrWhiteSpace(home)
            ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            : home;
    }
}

internal static class SessionLiveness
{
    static readonly TimeSpan Grace = TimeSpan.FromSeconds(30);

    public static void Apply(SessionState session)
    {
        if (session.Closed)
            return;
        if (!string.Equals(session.Client, "claude", StringComparison.Ordinal))
            return;

        var live = LiveClaudeSessions();
        if (live is null)
            return;
        if (live.Contains(session.SessionId))
        {
            ApplyClaudeWaiting(session);
            return;
        }
        if (DateTimeOffset.UtcNow - session.LastReport < Grace)
            return;

        session.Closed = true;
        session.Working = false;
        session.Permissions.Clear();
    }

    static void ApplyClaudeWaiting(SessionState session)
    {
        var waiting = ClaudeWaitingFor(session.SessionId);
        if (string.IsNullOrWhiteSpace(waiting))
            return;
        if (!waiting.Contains("dialog", StringComparison.OrdinalIgnoreCase)
            && !waiting.Contains("permission", StringComparison.OrdinalIgnoreCase)
            && !waiting.Contains("input", StringComparison.OrdinalIgnoreCase))
            return;
        if (session.Permissions.Count > 0 || Replay.CurrentRequests(session).Any())
            return;

        session.Working = false;
        session.Permissions.Add(new PermissionWait
        {
            Message = waiting,
            At = session.LastReport
        });
    }

    static string? ClaudeWaitingFor(string sessionId)
    {
        var dir = Path.Combine(SessionNames.Home(), ".claude", "sessions");
        if (!Directory.Exists(dir))
            return null;

        foreach (var file in Directory.EnumerateFiles(dir, "*.json"))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                var root = doc.RootElement;
                var id = Str(root, "sessionId") ?? Str(root, "session_id");
                if (!string.Equals(id, sessionId, StringComparison.Ordinal))
                    continue;
                var status = Str(root, "status");
                if (!string.Equals(status, "waiting", StringComparison.OrdinalIgnoreCase))
                    return null;
                return Str(root, "waitingFor") ?? "waiting";
            }
            catch
            {
            }
        }

        return null;
    }

    static HashSet<string>? LiveClaudeSessions()
    {
        var dir = Path.Combine(SessionNames.Home(), ".claude", "sessions");
        if (!Directory.Exists(dir))
            return null;

        var live = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(dir, "*.json"))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                var root = doc.RootElement;
                var id = Str(root, "sessionId") ?? Str(root, "session_id");
                if (string.IsNullOrWhiteSpace(id))
                    continue;
                if (TryPid(root, out var pid) && !PidAlive(pid))
                    continue;
                live.Add(id);
            }
            catch
            {
            }
        }

        return live;
    }

    static bool TryPid(JsonElement root, out int pid)
    {
        pid = 0;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("pid", out var value))
            return false;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out pid))
            return pid > 0;
        return value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out pid) && pid > 0;
    }

    static bool PidAlive(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch
        {
            return false;
        }
    }

    static string? Str(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var value))
            return null;
        return value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }
}
