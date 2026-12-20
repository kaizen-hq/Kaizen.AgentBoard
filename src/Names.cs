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

        try
        {
            foreach (var line in File.ReadLines(path))
            {
                if (string.IsNullOrWhiteSpace(line) || !line.Contains(sessionId, StringComparison.Ordinal))
                    continue;
                using var doc = JsonDocument.Parse(line);
                var root = doc.RootElement;
                var id = Str(root, "id") ?? Str(root, "thread_id") ?? Str(root, "session_id");
                if (!string.Equals(id, sessionId, StringComparison.Ordinal))
                    continue;
                return Str(root, "thread_name") ?? Str(root, "title") ?? Str(root, "name");
            }
        }
        catch
        {
        }

        return null;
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

    static string Home()
    {
        var home = Environment.GetEnvironmentVariable("HOME");
        return string.IsNullOrWhiteSpace(home)
            ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            : home;
    }
}
