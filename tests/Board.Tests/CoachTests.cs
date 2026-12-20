using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Board.Tests;

public class CoachTests
{
    [Fact]
    public void Offline_prints_the_guide()
    {
        using var home = new CoachHome();
        var result = Run(home, "coach --offline");
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Dashboard keys:", result.Stdout);
        Assert.Contains("board coach", result.Stdout);
    }

    [Fact]
    public void Prompt_includes_the_board_state_and_the_question()
    {
        using var home = new CoachHome();
        Run(home, "emit", stdin: """{"sessionId":"a","eventId":"a1","kind":"check_in","data":{"name":"Grok Diesel","task":"watch","client":"grok"}}""");
        Run(home, "emit", stdin: """{"sessionId":"a","eventId":"a2","kind":"request_attention","data":{"question":"Ship it?","blocking":true}}""");

        var result = Run(home, "coach --prompt \"what now?\"");
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("slot 1: BLOCKED, grok, \"Grok Diesel\"", result.Stdout);
        Assert.Contains("blocking question \"Ship it?\"", result.Stdout);
        Assert.Contains("--- user", result.Stdout);
        Assert.Contains("what now?", result.Stdout);
    }

    [Fact]
    public void Remote_url_is_refused_without_opt_in()
    {
        using var home = new CoachHome();
        var result = Run(home, "coach", env: new() { ["BOARD_COACH_URL"] = "http://example.com/v1" });
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("not a loopback address", result.Stderr);
    }

    [Fact]
    public void Missing_model_explains_setup_and_prints_the_guide()
    {
        using var home = new CoachHome();
        var result = Run(home, "coach", env: new() { ["BOARD_COACH_URL"] = $"http://127.0.0.1:{FreePort()}/v1" });
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("No answer from the local model", result.Stderr);
        Assert.Contains("Dashboard keys:", result.Stdout);
    }

    [Fact]
    public async Task Streams_the_answer_from_a_local_model()
    {
        using var home = new CoachHome();
        var port = FreePort();
        using var listener = new HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        string? requestBody = null;
        var server = Task.Run(async () =>
        {
            var context = await listener.GetContextAsync();
            using (var reader = new StreamReader(context.Request.InputStream))
                requestBody = await reader.ReadToEndAsync();
            context.Response.ContentType = "text/event-stream";
            var sse = new StringBuilder();
            foreach (var piece in new[] { "Press ", "J", " to jump." })
                sse.Append("data: ").Append(JsonSerializer.Serialize(new { choices = new[] { new { delta = new { content = piece } } } })).Append("\n\n");
            sse.Append("data: [DONE]\n\n");
            var bytes = Encoding.UTF8.GetBytes(sse.ToString());
            await context.Response.OutputStream.WriteAsync(bytes);
            context.Response.Close();
        });

        var result = await Task.Run(() => Run(home, "coach \"how do I jump?\"", env: new()
        {
            ["BOARD_COACH_URL"] = $"http://127.0.0.1:{port}/v1",
            ["BOARD_COACH_MODEL"] = "test-model"
        }));
        await server;

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("Press J to jump.", result.Stdout.Trim());
        using var doc = JsonDocument.Parse(requestBody!);
        Assert.Equal("test-model", doc.RootElement.GetProperty("model").GetString());
        Assert.True(doc.RootElement.GetProperty("stream").GetBoolean());
        var messages = doc.RootElement.GetProperty("messages");
        Assert.Equal("system", messages[0].GetProperty("role").GetString());
        Assert.Equal("how do I jump?", messages[1].GetProperty("content").GetString());
    }

    static int FreePort()
    {
        var socket = new TcpListener(IPAddress.Loopback, 0);
        socket.Start();
        var port = ((IPEndPoint)socket.LocalEndpoint).Port;
        socket.Stop();
        return port;
    }

    static Result Run(CoachHome home, string args, string? stdin = null, Dictionary<string, string>? env = null)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "dotnet",
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        psi.ArgumentList.Add("run");
        psi.ArgumentList.Add("--file");
        psi.ArgumentList.Add(BoardFile());
        psi.ArgumentList.Add("--");
        foreach (var part in SplitArgs(args))
            psi.ArgumentList.Add(part);
        psi.Environment["BOARD_HOME"] = home.Path;
        psi.Environment.Remove("BOARD_COACH_URL");
        psi.Environment.Remove("BOARD_COACH_MODEL");
        psi.Environment.Remove("BOARD_COACH_ALLOW_REMOTE");
        if (env is not null)
        {
            foreach (var pair in env)
                psi.Environment[pair.Key] = pair.Value;
        }

        using var process = Process.Start(psi)!;
        if (stdin is not null)
            process.StandardInput.Write(stdin);
        process.StandardInput.Close();
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        return new Result(process.ExitCode, stdout.Result, stderr.Result);
    }

    static string BoardFile()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = System.IO.Path.Combine(dir.FullName, "board.cs");
            if (File.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }

        throw new FileNotFoundException("board.cs not found");
    }

    static IEnumerable<string> SplitArgs(string args)
    {
        var current = new StringBuilder();
        var quoted = false;
        foreach (var c in args)
        {
            if (c == '"')
            {
                quoted = !quoted;
                continue;
            }

            if (!quoted && char.IsWhiteSpace(c))
            {
                if (current.Length > 0)
                {
                    yield return current.ToString();
                    current.Clear();
                }
                continue;
            }

            current.Append(c);
        }

        if (current.Length > 0)
            yield return current.ToString();
    }

    sealed record Result(int ExitCode, string Stdout, string Stderr);

    sealed class CoachHome : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "board-coach-" + Guid.NewGuid().ToString("N"));

        public CoachHome() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            try { Directory.Delete(Path, recursive: true); } catch { }
        }
    }
}
