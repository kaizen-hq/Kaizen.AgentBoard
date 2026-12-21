using System.Text;
using System.Text.Json;

// The one exception to ADR-0007's transcript rule (ADR-0037): for a Codex approval, read the turn's
// approvals_reviewer from the conversation file. Only turn_context lines are parsed; every other line,
// with its messages and tool data, is skipped as text. Nothing from the file is stored but the answer.
internal static class CodexTurnSettings
{
    const int Chunk = 256 * 1024;
    const long MaxRead = 64L * 1024 * 1024;

    // True when the turn's approvals are reviewed by Codex, false when by the user, null when unknown.
    public static bool? AutoReview(string? transcriptPath, string? turnId)
    {
        var reviewer = Reviewer(transcriptPath, turnId);
        return reviewer is null ? null : reviewer == "auto_review";
    }

    static string? Reviewer(string? path, string? turnId)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) || !File.Exists(path))
            return null;
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var length = file.Length;
            var window = (long)Chunk;
            while (true)
            {
                var start = Math.Max(0, length - window);
                var bytes = new byte[length - start];
                file.Position = start;
                file.ReadExactly(bytes);
                var lines = Encoding.UTF8.GetString(bytes).Split('\n');
                // The first line of a window that starts mid-file may be cut; the next window covers it.
                for (var i = lines.Length - 1; i >= (start > 0 ? 1 : 0); i--)
                {
                    var line = lines[i];
                    if (!line.Contains("\"turn_context\"", StringComparison.Ordinal))
                        continue;
                    var found = Read(line, turnId);
                    if (found is not null)
                        return found;
                }

                if (start == 0 || window >= MaxRead)
                    return null;
                window *= 4;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    static string? Read(string line, string? turnId)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("type", out var type) || type.GetString() != "turn_context"
                || !root.TryGetProperty("payload", out var payload) || payload.ValueKind != JsonValueKind.Object)
                return null;
            if (!string.IsNullOrWhiteSpace(turnId)
                && (!payload.TryGetProperty("turn_id", out var id) || id.GetString() != turnId))
                return null;
            return payload.TryGetProperty("approvals_reviewer", out var reviewer) && reviewer.ValueKind == JsonValueKind.String
                ? reviewer.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
