using System.Text.Json;
using System.Text.Json.Nodes;
using Tomlyn;
using Tomlyn.Model;
using Tomlyn.Serialization;

internal static class Setup
{
    public static int Run(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("board setup <codex|claude|grok> [--apply]");
            return 1;
        }

        var client = args[0].Trim().ToLowerInvariant();
        var apply = args.Contains("--apply");
        if (client is not ("codex" or "claude" or "grok"))
        {
            Console.Error.WriteLine($"unsupported client '{client}'");
            return 1;
        }

        var exe = StableExecutable(Environment.GetEnvironmentVariable("BOARD_SETUP_EXE") is { Length: > 0 } test ? test : Environment.ProcessPath ?? "board");
        var home = Environment.GetEnvironmentVariable("HOME");
        if (string.IsNullOrWhiteSpace(home))
            home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return client switch
        {
            "claude" => SetupClaude(Path.Combine(home, ".claude", "settings.json"), Path.Combine(home, ".claude.json"), exe, apply),
            "grok" => SetupGrok(Path.Combine(home, ".grok", "hooks", "board.json"), Path.Combine(home, ".grok", "config.toml"), exe, apply),
            _ => SetupCodex(Path.Combine(home, ".codex", "hooks.json"), Path.Combine(home, ".codex", "config.toml"), exe, apply)
        };
    }

    // Claude Code reads hooks from ~/.claude/settings.json but user MCP servers only from ~/.claude.json,
    // the file that `claude mcp add --scope user` writes. An mcpServers entry in settings.json is ignored.
    static int SetupClaude(string settingsPath, string userConfigPath, string exe, bool apply)
    {
        Console.WriteLine($"Claude settings: {settingsPath}");
        Console.WriteLine($"Claude user config: {userConfigPath}");
        Console.WriteLine($"Hook command: {exe} hook claude");
        Console.WriteLine($"MCP command: {exe} mcp");
        if (!apply)
        {
            Console.WriteLine("Preview only. Re-run with --apply to write.");
            return 0;
        }

        var root = ReadJsonObject(settingsPath);
        var hooks = root["hooks"] as JsonObject ?? new JsonObject();
        root["hooks"] = hooks;
        foreach (var eventName in HookEvents)
            AddHook(hooks, eventName, $"{exe} hook claude", "claude");

        // Earlier versions wrote the server here, where Claude Code never reads it.
        if (root["mcpServers"] is JsonObject stale)
        {
            stale.Remove("board");
            if (stale.Count == 0)
                root.Remove("mcpServers");
        }

        WriteJson(settingsPath, root);

        var user = ReadJsonObject(userConfigPath);
        var mcp = user["mcpServers"] as JsonObject ?? new JsonObject();
        user["mcpServers"] = mcp;
        mcp["board"] = new JsonObject
        {
            ["type"] = "stdio",
            ["command"] = exe,
            ["args"] = new JsonArray("mcp"),
            ["env"] = new JsonObject()
        };
        WriteJson(userConfigPath, user);
        Console.WriteLine("Wrote Claude settings and the user MCP server. Start a new Claude process to load them.");
        return 0;
    }

    static int SetupGrok(string hooksPath, string configPath, string exe, bool apply)
    {
        Console.WriteLine($"Grok hooks: {hooksPath}");
        Console.WriteLine($"Grok config: {configPath}");
        Console.WriteLine($"Hook command: {exe} hook grok");
        Console.WriteLine($"MCP command: {exe} mcp");
        if (!apply)
        {
            Console.WriteLine("Preview only. Re-run with --apply to write.");
            return 0;
        }

        var hookRoot = new JsonObject { ["hooks"] = new JsonObject() };
        if (File.Exists(hooksPath))
            hookRoot = JsonNode.Parse(File.ReadAllText(hooksPath)) as JsonObject ?? hookRoot;
        var hooks = hookRoot["hooks"] as JsonObject ?? new JsonObject();
        hookRoot["hooks"] = hooks;
        foreach (var eventName in HookEvents)
            AddHook(hooks, eventName, $"{exe} hook grok", "grok");
        BoardStore.EnsureDir(Path.GetDirectoryName(hooksPath)!);
        BoardStore.WriteAtomic(hooksPath, hookRoot.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

        UpsertTomlMcp(configPath, exe);
        Console.WriteLine("Wrote Grok hooks and MCP config. Start a new Grok process to load them.");
        return 0;
    }

    // Homebrew runs board from a versioned Cellar folder that an upgrade deletes. Hooks must call the
    // stable link in the prefix's bin folder, so that they keep working after `brew upgrade`.
    internal static string StableExecutable(string path)
    {
        var marker = $"{Path.DirectorySeparatorChar}Cellar{Path.DirectorySeparatorChar}";
        var at = path.IndexOf(marker, StringComparison.Ordinal);
        if (at < 0)
            return path;
        var link = Path.Combine(path[..at], "bin", Path.GetFileName(path));
        return File.Exists(link) ? link : path;
    }

    static int SetupCodex(string hooksPath, string configPath, string exe, bool apply)
    {
        Console.WriteLine($"Codex hooks: {hooksPath}");
        Console.WriteLine($"Codex config: {configPath}");
        Console.WriteLine($"Hook command: {exe} hook codex");
        Console.WriteLine($"MCP command: {exe} mcp");
        if (!apply)
        {
            Console.WriteLine("Preview only. Re-run with --apply to write.");
            return 0;
        }

        var hookRoot = new JsonObject { ["hooks"] = new JsonObject() };
        if (File.Exists(hooksPath))
            hookRoot = JsonNode.Parse(File.ReadAllText(hooksPath)) as JsonObject ?? hookRoot;
        var hooks = hookRoot["hooks"] as JsonObject ?? new JsonObject();
        hookRoot["hooks"] = hooks;
        foreach (var eventName in HookEvents)
            AddHook(hooks, eventName, $"{exe} hook codex", "codex");
        BoardStore.EnsureDir(Path.GetDirectoryName(hooksPath)!);
        BoardStore.WriteAtomic(hooksPath, hookRoot.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        UpsertTomlMcp(configPath, exe);
        Console.WriteLine("Wrote Codex hooks and MCP config. Running Codex processes keep the old config: quit the Codex sessions, run pkill -f 'codex app-server', then start Codex again.");
        return 0;
    }

    static readonly string[] HookEvents =
    [
        "SessionStart", "SessionEnd", "UserPromptSubmit", "Stop", "StopFailure",
        "PreToolUse", "PostToolUse", "PostToolUseFailure", "PermissionRequest",
        "Notification", "SubagentStart", "SubagentStop"
    ];

    // Keep exactly one Board hook for the client on this event. Any other Board hook command, such as an
    // old Homebrew Cellar path or a second build, is removed, so running setup again repairs the config.
    static void AddHook(JsonObject hooks, string eventName, string command, string client)
    {
        var groups = hooks[eventName] as JsonArray ?? new JsonArray();
        hooks[eventName] = groups;
        var suffix = " hook " + client;
        var kept = false;
        foreach (var group in groups.OfType<JsonObject>().ToList())
        {
            if (group["hooks"] is not JsonArray inner)
                continue;
            foreach (var hook in inner.OfType<JsonObject>().ToList())
            {
                var existing = hook["command"]?.GetValue<string>();
                if (existing is null || (existing != command && !existing.EndsWith(suffix, StringComparison.Ordinal)))
                    continue;
                if (!kept)
                {
                    hook["command"] = command;
                    kept = true;
                }
                else
                {
                    inner.Remove(hook);
                }
            }

            if (inner.Count == 0)
                groups.Remove(group);
        }

        if (kept)
            return;

        var newHook = new JsonObject
        {
            ["type"] = "command",
            ["command"] = command
        };
        var newInner = new JsonArray();
        newInner.Add((JsonNode)newHook);
        var newGroup = new JsonObject { ["hooks"] = newInner };
        groups.Add((JsonNode)newGroup);
    }

    static JsonObject ReadJsonObject(string path)
    {
        if (!File.Exists(path))
            return new JsonObject();
        return JsonNode.Parse(File.ReadAllText(path)) as JsonObject
            ?? throw new InvalidOperationException($"invalid JSON in {path}");
    }

    static void WriteJson(string path, JsonObject root)
    {
        BoardStore.EnsureDir(Path.GetDirectoryName(path)!);
        // Relaxed escaping keeps characters such as < > & ' and non-ASCII text as they were written.
        BoardStore.WriteAtomic(path, root.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        }));
    }

    static void UpsertTomlMcp(string path, string exe)
    {
        var model = new TomlTable();
        if (File.Exists(path))
        {
            model = TomlSerializer.Deserialize(File.ReadAllText(path), BoardTomlContext.Default.TomlTable)
                ?? throw new InvalidOperationException($"invalid TOML in {path}");
        }

        TomlTable servers;
        if (model.TryGetValue("mcp_servers", out var existing) && existing is TomlTable table)
        {
            servers = table;
        }
        else
        {
            servers = new TomlTable();
            model["mcp_servers"] = servers;
        }

        servers["board"] = new TomlTable
        {
            ["command"] = exe,
            ["args"] = new TomlArray { "mcp" }
        };

        BoardStore.EnsureDir(Path.GetDirectoryName(path)!);
        BoardStore.WriteAtomic(path, TomlSerializer.Serialize(model, BoardTomlContext.Default.TomlTable));
    }
}

[TomlSerializable(typeof(TomlTable))]
internal partial class BoardTomlContext : TomlSerializerContext;

