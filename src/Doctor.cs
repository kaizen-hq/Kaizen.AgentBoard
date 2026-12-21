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

            if (config.Kind == "hooks" && config.Client == "claude" && commands.Any(c => c.EndsWith(" mcp", StringComparison.Ordinal)))
                problems.Add("~/.claude/settings.json has an old Board MCP entry that Claude Code ignores. Run: board setup claude --apply");
            if (config.Kind == "mcp" && config.Client == "claude" && commands.Count == 0)
                problems.Add("Claude Code has no Board MCP server in ~/.claude.json. Run: board setup claude --apply");
        }

        report.AppendLine();
        report.AppendLine("== board processes");
        var processes = BoardProcesses();
        report.Append(processes.Length == 0 ? "(none)\n" : processes);
        report.AppendLine();

        var view = Replay.Build(store);
        report.AppendLine("== store");
        report.AppendLine($"sessions: {view.Sessions.Count}, live: {Replay.Live(view.Sessions).Count}");
        foreach (var diagnostic in view.Diagnostics)
            report.AppendLine($"diagnostic: {diagnostic}");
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

    static string BoardProcesses()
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
            var parts = line.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 && byPid.TryGetValue(parts[1], out var parent))
                result.AppendLine($"  parent: {Shorten(parent)}");
        }

        return result.ToString();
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
