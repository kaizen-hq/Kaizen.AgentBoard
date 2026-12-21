using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

// board doctor: put what an investigation needs into one zip, and print what it holds and where it is.
// It copies Board's own store, and only Board's entries from client configs: whole client config files
// can hold API keys or account data.
internal static class Doctor
{
    sealed record ConfigFile(string Client, string Kind, string Path);

    public static int Run(string[] args)
    {
        string? output = null;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--out" && i + 1 < args.Length)
                output = args[++i];
            else
            {
                Console.Error.WriteLine("usage: board doctor [--out <file.zip>]");
                return 2;
            }
        }

        var home = Environment.GetEnvironmentVariable("HOME");
        if (string.IsNullOrWhiteSpace(home))
            home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        if (output is null)
        {
            var desktop = Path.Combine(home, "Desktop");
            output = Path.Combine(Directory.Exists(desktop) ? desktop : Environment.CurrentDirectory, $"board-doctor-{stamp}.zip");
        }

        output = Path.GetFullPath(output);
        var store = new BoardStore();
        var report = new StringBuilder();
        var problems = new List<string>();

        report.AppendLine($"board doctor {DateTimeOffset.Now:O}");
        report.AppendLine($"board version: {BoardVersion.Value}");
        report.AppendLine($"executable: {Environment.ProcessPath}");
        report.AppendLine($"os: {RuntimeInformation.OSDescription} {RuntimeInformation.OSArchitecture}");
        report.AppendLine($"store: {store.Root}");
        report.AppendLine();

        report.AppendLine("== clients");
        foreach (var client in new[] { "codex", "claude", "grok" })
            report.AppendLine($"{client} --version: {ClientVersion(client)}");
        report.AppendLine();

        report.AppendLine("== Board entries in client configs");
        var configs = new[]
        {
            new ConfigFile("codex", "hooks", Path.Combine(home, ".codex", "hooks.json")),
            new ConfigFile("codex", "mcp", Path.Combine(home, ".codex", "config.toml")),
            new ConfigFile("claude", "hooks", Path.Combine(home, ".claude", "settings.json")),
            new ConfigFile("claude", "mcp", Path.Combine(home, ".claude.json")),
            new ConfigFile("grok", "hooks", Path.Combine(home, ".grok", "hooks", "board.json")),
            new ConfigFile("grok", "mcp", Path.Combine(home, ".grok", "config.toml"))
        };
        var entries = new StringBuilder();
        foreach (var config in configs)
        {
            if (!File.Exists(config.Path))
            {
                report.AppendLine($"{config.Client} {config.Kind}: {config.Path} (no file)");
                continue;
            }

            var commands = BoardCommands(File.ReadAllText(config.Path));
            report.AppendLine($"{config.Client} {config.Kind}: {config.Path} ({commands.Count} Board commands)");
            entries.AppendLine($"# {config.Client} {config.Kind}: {config.Path}");
            foreach (var command in commands)
            {
                var exe = Executable(command);
                var exists = File.Exists(exe);
                entries.AppendLine(command);
                report.AppendLine($"  {(exists ? "ok     " : "MISSING")} {command}");
                if (!exists)
                    problems.Add($"{config.Client} {config.Kind} calls {exe}, which does not exist. Run: board setup {config.Client} --apply");
            }

            var hookCommands = commands.Where(c => c.EndsWith(" hook " + config.Client, StringComparison.Ordinal)).ToList();
            if (config.Kind == "hooks" && hookCommands.Count > 1)
                problems.Add($"{config.Client} has {hookCommands.Count} different Board hooks, so each event runs {hookCommands.Count} Board programs. Run: board setup {config.Client} --apply");

            if (config.Kind == "hooks" && config.Client == "claude" && commands.Any(c => c.EndsWith(" mcp", StringComparison.Ordinal)))
                problems.Add("~/.claude/settings.json has an old Board MCP entry that Claude Code ignores. Run: board setup claude --apply");
            if (config.Kind == "mcp" && config.Client == "claude" && commands.Count == 0)
                problems.Add("Claude Code has no Board MCP server in ~/.claude.json. Run: board setup claude --apply");
        }

        report.AppendLine();
        report.AppendLine("== board processes");
        var processes = BoardProcesses(problems);
        report.Append(processes.Length == 0 ? "(none)\n" : processes);
        report.AppendLine();

        var view = Replay.Build(store);
        report.AppendLine("== store");
        report.AppendLine($"sessions: {view.Sessions.Count}, live: {Replay.Live(view.Sessions).Count}");
        foreach (var diagnostic in view.Diagnostics)
            report.AppendLine($"diagnostic: {diagnostic}");
        SilentHooks(store.Root, problems, report);
        report.AppendLine();

        report.AppendLine("== problems");
        report.AppendLine(problems.Count == 0 ? "(none found)" : string.Join('\n', problems));

        var snapshot = Snapshot.From(view);
        var captured = new List<(string Name, long Bytes)>();
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        using (var zip = ZipFile.Open(output, ZipArchiveMode.Create))
        {
            captured.Add(AddText(zip, "doctor.txt", report.ToString()));
            captured.Add(AddText(zip, "client-entries.txt", entries.ToString()));
            captured.Add(AddText(zip, "list.json", BoardJson.Serialize(snapshot)));
            if (Directory.Exists(store.Root))
            {
                foreach (var path in Directory.EnumerateFiles(store.Root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
                {
                    var name = "store/" + Path.GetRelativePath(store.Root, path).Replace('\\', '/');
                    try
                    {
                        using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
                        using var target = entry.Open();
                        source.CopyTo(target);
                        captured.Add((name, source.Length));
                    }
                    catch (IOException)
                    {
                    }
                }
            }
        }

        Console.Write(report.ToString());
        Console.WriteLine();
        Console.WriteLine($"Captured {captured.Count} files:");
        foreach (var (name, bytes) in captured)
            Console.WriteLine($"  {name} ({bytes:N0} bytes)");
        Console.WriteLine();
        Console.WriteLine($"Wrote {output}");
        return 0;
    }

    static (string, long) AddText(ZipArchive zip, string name, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using (var stream = entry.Open())
            stream.Write(bytes);
        return (name, bytes.Length);
    }

    // Every string in the file that runs Board: "<exe> hook <client>" or "<exe> mcp", and a TOML command
    // whose next args line is ["mcp"]. Only these lines leave the machine, never the rest of the file.
    internal static List<string> BoardCommands(string text)
    {
        var found = new List<string>();
        foreach (Match match in Regex.Matches(text, "\"((?:[^\"\\\\]|\\\\.)*)\""))
        {
            var value = match.Groups[1].Value.Replace("\\\\", "\\").Replace("\\\"", "\"");
            if (Regex.IsMatch(value, @"\S*board\S* (hook \w+|mcp)$"))
                found.Add(value);
        }

        // TOML and JSON MCP entries keep the command and its args apart.
        foreach (Match match in Regex.Matches(text, "\"?command\"?\\s*[=:]\\s*\"([^\"]*board[^\"]*)\"[^\\[{}]*?\"?args\"?\\s*[=:]\\s*\\[\\s*\"mcp\"\\s*\\]"))
            found.Add(match.Groups[1].Value + " mcp");
        return found.Distinct(StringComparer.Ordinal).ToList();
    }

    static string Executable(string command)
    {
        command = command.Trim();
        if (command.StartsWith('"'))
        {
            var end = command.IndexOf('"', 1);
            return end > 0 ? command[1..end] : command.Trim('"');
        }

        var space = command.IndexOf(' ');
        return space < 0 ? command : command[..space];
    }

    static string ClientVersion(string client)
    {
        var output = Capture(client, ["--version"]);
        return output is null ? "not found" : output.Split('\n')[0].Trim();
    }

    static string BoardProcesses(List<string> problems)
    {
        var ps = Capture("ps", ["-axo", "pid=,ppid=,lstart=,command="]);
        if (ps is null)
            return "";
        var lines = ps.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var byPid = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in lines)
        {
            var parts = line.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2)
                byPid[parts[0]] = line.Trim();
        }

        var result = new StringBuilder();
        foreach (var line in lines.Select(l => l.Trim()))
        {
            if (!Regex.IsMatch(line, @"board (mcp|hook)\b") || line.Contains("doctor", StringComparison.Ordinal))
                continue;
            result.AppendLine(line);
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            byPid.TryGetValue(parts.Length >= 2 ? parts[1] : "", out var parent);
            if (parent is not null)
                result.AppendLine($"  parent: {Shorten(parent)}");

            // pid, ppid, five lstart words, then the program path.
            if (parts.Length > 7 && parts[7].StartsWith('/') && !File.Exists(parts[7]))
            {
                result.AppendLine($"  MISSING program: {parts[7]}");
                problems.Add($"Process {parts[0]} runs {parts[7]}, which no longer exists. The client that started it still uses an old Board path, "
                    + "and its hooks fail without an error. " + RestartAdvice(parent));
            }
        }

        return result.ToString();
    }

    static string RestartAdvice(string? parent)
    {
        if (parent is null)
            return "Restart the client.";
        if (parent.Contains("codex app-server", StringComparison.Ordinal))
            return "Quit the Codex sessions, then run: pkill -f 'codex app-server'. Then start Codex again.";
        if (parent.Contains("codex", StringComparison.Ordinal))
            return "Restart that Codex session.";
        if (parent.Contains("grok", StringComparison.Ordinal))
            return "Restart that Grok session.";
        if (parent.Contains("claude", StringComparison.Ordinal))
            return "Restart that Claude session.";
        return "Restart the client that started it.";
    }

    // A client whose agents still send MCP reports long after its last hook event has hooks that fail.
    static void SilentHooks(string root, List<string> problems, StringBuilder report)
    {
        var events = Path.Combine(root, "events");
        if (!Directory.Exists(events))
            return;
        var lastHook = new Dictionary<string, DateTimeOffset>(StringComparer.Ordinal);
        var lastMcp = new Dictionary<string, DateTimeOffset>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(events, "*.ndjson"))
        {
            string? client = null;
            DateTimeOffset? hook = null, mcp = null;
            foreach (var line in File.ReadLines(file))
            {
                try
                {
                    using var doc = JsonDocument.Parse(line);
                    var root2 = doc.RootElement;
                    if (!root2.TryGetProperty("via", out var via) || !root2.TryGetProperty("at", out var at) || !at.TryGetDateTimeOffset(out var time))
                        continue;
                    var name = via.GetString() ?? "";
                    if (name.StartsWith("hook:", StringComparison.Ordinal))
                    {
                        client = name[5..];
                        hook = hook is null || time > hook ? time : hook;
                    }
                    else if (name == "mcp")
                        mcp = mcp is null || time > mcp ? time : mcp;
                }
                catch (JsonException)
                {
                }
            }

            if (client is null || hook is null)
                continue;
            if (!lastHook.TryGetValue(client, out var h) || hook > h)
                lastHook[client] = hook.Value;
            if (mcp is not null && (!lastMcp.TryGetValue(client, out var m) || mcp > m))
                lastMcp[client] = mcp.Value;
        }

        foreach (var (client, hook) in lastHook.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var mcp = lastMcp.GetValueOrDefault(client);
            report.AppendLine($"{client}: last hook event {hook.ToLocalTime():yyyy-MM-dd HH:mm}, last MCP report from a hooked session {(mcp == default ? "none" : mcp.ToLocalTime().ToString("yyyy-MM-dd HH:mm"))}");
            if (mcp - hook > TimeSpan.FromMinutes(30))
                problems.Add($"{client} hooks have not reported since {hook.ToLocalTime():yyyy-MM-dd HH:mm}, but {client} agents sent MCP reports until {mcp.ToLocalTime():yyyy-MM-dd HH:mm}. "
                    + $"Their cards show a stale state. Run: board setup {client} --apply, then restart {client}"
                    + (client == "codex" ? " (quit the sessions, then run: pkill -f 'codex app-server')." : "."));
        }
    }

    static string Shorten(string text) => text.Length > 200 ? text[..200] + "…" : text;

    static string? Capture(string file, string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = file,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            foreach (var arg in args)
                psi.ArgumentList.Add(arg);
            using var process = Process.Start(psi);
            if (process is null)
                return null;
            process.StandardInput.Close();
            var output = process.StandardOutput.ReadToEndAsync();
            _ = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(TimeSpan.FromSeconds(10)))
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                return "timed out";
            }

            return output.GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return null;
        }
    }
}
