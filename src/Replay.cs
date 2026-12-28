internal sealed class AttentionRequest
{
    public string RequestId { get; set; } = "";
    public string Question { get; set; } = "";
    public string? Recommendation { get; set; }
    public bool Blocking { get; set; }
    public bool Earlier { get; set; }
    public DateTimeOffset At { get; set; }
}

internal sealed class PermissionWait
{
    public string? ToolUseId { get; set; }
    public string? ToolName { get; set; }
    public string? TurnId { get; set; }
    public string Message { get; set; } = "";
    public DateTimeOffset At { get; set; }
    public bool AutoReview { get; set; }
}

internal sealed class SessionState
{
    public string SessionId { get; set; } = "";
    public int Slot { get; set; }
    public string? Name { get; set; }
    public string? ConversationName { get; set; }
    public string? Client { get; set; }
    public string? Task { get; set; }
    public string? Project { get; set; }
    public string? Message { get; set; }
    public string? ParentSessionId { get; set; }
    public string? AgentType { get; set; }
    // Set after replay for a subagent: the parent's name and slot (0 when the parent has no slot).
    public string? ParentName { get; set; }
    public int ParentSlot { get; set; }
    public string? Cwd { get; set; }
    public bool Closed { get; set; }
    public bool Working { get; set; }
    public bool Failed { get; set; }
    public bool Completed { get; set; }
    public bool Detected { get; set; }
    public bool SawHook { get; set; }
    public string? CurrentTurnId { get; set; }
    public double? ProgressCurrent { get; set; }
    public double? ProgressTotal { get; set; }
    public string? ProgressUnits { get; set; }
    public DateTimeOffset LastReport { get; set; }
    public DateTimeOffset? OutcomeAt { get; set; }
    public List<AttentionRequest> Requests { get; } = [];
    public List<PermissionWait> Permissions { get; } = [];
    public SavedLocation? Destination { get; set; }
}

internal sealed class BoardView
{
    public List<SessionState> Sessions { get; } = [];
    public List<string> Diagnostics { get; } = [];
}

internal static class Replay
{
    public static BoardView Build(BoardStore store)
    {
        var view = new BoardView();
        var events = store.ReadEvents(view.Diagnostics);
        ApplyAliases(store, events);
        var sessions = new Dictionary<string, SessionState>(StringComparer.Ordinal);
        var locations = store.ReadLocations();

        foreach (var ev in events)
        {
            if (!sessions.TryGetValue(ev.SessionId, out var session))
            {
                session = new SessionState { SessionId = ev.SessionId };
                sessions[ev.SessionId] = session;
            }

            Apply(session, ev);
        }

        foreach (var session in sessions.Values)
        {
            if (locations.Locations.TryGetValue(session.SessionId, out var location))
                session.Destination = location;
            SessionNames.Apply(session);
            SessionLiveness.Apply(session);
            view.Sessions.Add(session);
        }

        store.ReconcileSlots(view.Sessions);
        var slots = store.ReadSlots();
        foreach (var session in view.Sessions)
            session.Slot = slots.Slots.TryGetValue(session.SessionId, out var slot) ? slot : 0;

        foreach (var session in view.Sessions.Where(ListExpired))
            store.HoldOffSlot(session.SessionId);

        foreach (var session in view.Sessions.Where(IsSubagent))
        {
            if (sessions.TryGetValue(session.ParentSessionId!, out var parent))
            {
                session.ParentName = DisplayName(parent);
                session.ParentSlot = parent.Slot;
            }
        }

        view.Sessions.Sort(static (a, b) => a.Slot.CompareTo(b.Slot));
        return view;
    }

    public static void Apply(SessionState session, BoardEvent ev)
    {
        session.LastReport = ev.At;
        if (ev.Via.StartsWith("hook:", StringComparison.Ordinal))
            session.SawHook = true;
        var d = ev.Data;
        if (!string.IsNullOrWhiteSpace(d.Client))
            session.Client = PreferClient(session.Client, d.Client);
        if (!string.IsNullOrWhiteSpace(d.Project))
            session.Project = d.Project;
        if (!string.IsNullOrWhiteSpace(d.Cwd))
        {
            session.Cwd = d.Cwd;
            if (string.IsNullOrWhiteSpace(session.Project))
                session.Project = Path.GetFileName(d.Cwd.TrimEnd(Path.DirectorySeparatorChar));
        }
        if (!string.IsNullOrWhiteSpace(d.ParentSessionId))
            session.ParentSessionId = d.ParentSessionId;
        if (!string.IsNullOrWhiteSpace(d.AgentType))
            session.AgentType = d.AgentType;
        if (!string.IsNullOrWhiteSpace(d.Name))
            session.Name = d.Name;

        switch (ev.Kind)
        {
            case "check_in":
                if (session.Completed || session.Failed)
                    ResetWork(session);
                session.Task = d.Task ?? d.Name ?? session.Task;
                session.Working = true;
                session.Closed = false;
                session.Message = d.Message ?? session.Task;
                break;
            case "update_status":
                session.Message = d.Message ?? session.Message;
                ResumeWork(session);
                Resolve(session, d.ResolvedRequestId ?? d.RequestId);
                break;
            case "set_progress":
                session.ProgressCurrent = d.Current;
                session.ProgressTotal = d.Total;
                session.ProgressUnits = d.Units;
                ResumeWork(session);
                break;
            case "request_attention":
                UpsertRequest(session, d, ev.At);
                break;
            case "attention.resolved":
                Resolve(session, d.RequestId ?? d.ResolvedRequestId);
                break;
            case "complete":
                session.Completed = d.Ok == true;
                session.Failed = d.Ok == false;
                session.Working = false;
                session.OutcomeAt = ev.At;
                session.Message = d.Summary ?? d.Message ?? session.Message;
                break;
            case "check_out":
                if (ev.Via == "mcp" && session.SawHook)
                {
                    session.Working = false;
                    break;
                }
                session.Closed = true;
                session.Working = false;
                session.Permissions.Clear();
                break;
            case "session.ended":
                session.Closed = true;
                session.Working = false;
                session.Permissions.Clear();
                break;
            case "session.started":
                session.Closed = false;
                session.Client ??= d.Client;
                break;
            case "turn.started":
                if (!string.IsNullOrWhiteSpace(d.TurnId))
                    session.CurrentTurnId = d.TurnId;
                ResumeWork(session);
                // The operator's answer to a question tool arrives as the next prompt.
                EndToolQuestions(session);
                foreach (var request in session.Requests.Where(r => r.Blocking && !r.Earlier))
                    request.Earlier = true;
                break;
            case "turn.ended":
                ClearTurnPermissions(session, d.TurnId);
                if (IsCurrentTurn(session, d.TurnId))
                {
                    MarkReady(session, ev.At);
                    ClearToolMessage(session);
                }
                break;
            case "task.completed":
                session.Completed = true;
                session.Failed = false;
                session.Working = false;
                session.OutcomeAt = ev.At;
                session.Message = d.Summary ?? d.Message ?? session.Message;
                foreach (var request in session.Requests.Where(r => r.Blocking && !r.Earlier))
                    request.Earlier = true;
                ClearTurnPermissions(session, d.TurnId);
                break;
            case "task.failed":
                session.Failed = true;
                session.Completed = false;
                session.Working = false;
                session.OutcomeAt = ev.At;
                session.Message = d.Summary ?? d.Message ?? session.Message;
                break;
            case "tool.started" when IsQuestionTool(d.ToolName):
                ResumeWork(session);
                ClearAnonymousPermissions(session);
                AskToolQuestion(session, d, ev.At);
                break;
            case "tool.finished" when IsQuestionTool(d.ToolName):
                ClearPermission(session, d.ToolUseId, d.ToolName);
                // A synchronous question tool returns with the answer; the async one returns at once.
                if (!d.ToolName!.EndsWith("_async", StringComparison.Ordinal))
                    EndToolQuestions(session);
                break;
            case "permission.pending" when IsQuestionTool(d.ToolName):
                AskToolQuestion(session, d, ev.At);
                break;
            case "tool.started":
                ResumeWork(session);
                ClearAnonymousPermissions(session);
                session.Message = d.ToolName is null ? session.Message : $"Running {d.ToolName}";
                break;
            case "tool.finished":
                ClearPermission(session, d.ToolUseId, d.ToolName);
                ClearAnonymousPermissions(session);
                ClearFinishedTool(session, d.ToolName);
                break;
            case "tool.failed":
                ClearPermission(session, d.ToolUseId, d.ToolName);
                session.Message = d.Message ?? (d.ToolName is null ? "Tool failed" : $"{d.ToolName} failed");
                break;
            case "permission.pending":
                session.Permissions.Add(new PermissionWait
                {
                    ToolUseId = d.ToolUseId,
                    ToolName = d.ToolName,
                    TurnId = d.TurnId ?? session.CurrentTurnId,
                    Message = d.Message ?? d.ToolName ?? "Permission needed",
                    At = ev.At,
                    AutoReview = d.AutoReview == true
                });
                break;
            case "notification":
                ApplyNotification(session, d, ev.At);
                break;
            case "subagent.started":
                session.Working = true;
                break;
            case "subagent.stopped":
                session.Permissions.Clear();
                ClearToolMessage(session);
                if (IsSubagent(session))
                {
                    // A finished subagent has nothing to review; its parent card carries the result.
                    session.Closed = true;
                    session.Working = false;
                    session.Completed = false;
                }
                else
                {
                    MarkReady(session, ev.At);
                }
                break;
            case "destination.registered":
                break;
        }
    }

    public static string PrimaryLabel(SessionState session)
    {
        if (CurrentRequests(session).Any(r => r.Blocking))
            return "BLOCKED";
        if (CurrentRequests(session).Any(r => !r.Blocking))
            return "QUESTION";
        if (session.Permissions.Count > 0)
            return "APPROVAL";
        if (session.Failed)
            return "FAILED";
        if (session.Completed && !ReadyExpired(session))
            return "READY";
        if (session.Closed)
            return "ENDED";
        if (session.Working)
            return Quiet(session, TimeSpan.FromMinutes(30)) ? "STALE" : "WORKING";
        if (session.Detected)
            return "DETECTED";
        return "IDLE";
    }

    public static string SnapshotState(SessionState session)
    {
        var label = PrimaryLabel(session);
        return label == "READY" ? "review" : label.ToLowerInvariant();
    }

    // Every open approval is one that Codex's auto-review decides, so the card can say so.
    public static bool AutoReviewed(SessionState session) =>
        PrimaryLabel(session) == "APPROVAL" && session.Permissions.All(p => p.AutoReview);

    public static bool IsLive(SessionState session) => PrimaryLabel(session) != "ENDED";

    // A session on the list, with no report for an hour, leaves the board until it reports again.
    public static bool ListExpired(SessionState session) =>
        IsLive(session)
        && session.Slot is < 1 or > 12
        && Quiet(session, TimeSpan.FromHours(1))
        && !CurrentRequests(session).Any()
        && session.Permissions.Count == 0;

    // Codex names these threads memories_v2. The same label on another client is ordinary work.
    public static bool IsMemoryAgent(SessionState session) =>
        string.Equals(session.Client, "codex", StringComparison.OrdinalIgnoreCase)
        && (MemoryLabel(session.Name)
            || MemoryLabel(session.Task)
            || MemoryLabel(session.ConversationName)
            || MemoryLabel(session.AgentType)
            || MemoryLabel(session.SessionId)
            || MemoryLabel(session.Project)
            || MemoryPath(session.Cwd));

    static bool Quiet(SessionState session, TimeSpan window) =>
        DateTimeOffset.UtcNow - session.LastReport >= window;

    static bool MemoryLabel(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;
        var text = value.Trim();
        return text.Equals("memories_v2", StringComparison.OrdinalIgnoreCase)
            || text.Equals("memory_v2", StringComparison.OrdinalIgnoreCase)
            || text.Equals("memories-v2", StringComparison.OrdinalIgnoreCase)
            || text.Equals("memory-v2", StringComparison.OrdinalIgnoreCase)
            || text.Contains("memories_v2", StringComparison.OrdinalIgnoreCase)
            || text.Contains("memory_v2", StringComparison.OrdinalIgnoreCase);
    }

    static bool MemoryPath(string? cwd)
    {
        if (string.IsNullOrWhiteSpace(cwd))
            return false;
        return cwd.Contains("memory-v2", StringComparison.OrdinalIgnoreCase)
            || cwd.Contains("memory_v2", StringComparison.OrdinalIgnoreCase)
            || cwd.Contains("memories_v2", StringComparison.OrdinalIgnoreCase);
    }

    public static List<SessionState> Live(IEnumerable<SessionState> sessions) =>
        sessions.Where(session => IsLive(session) && !ListExpired(session)).ToList();

    public static string Section(SessionState session) => PrimaryLabel(session) switch
    {
        "BLOCKED" or "QUESTION" or "APPROVAL" or "FAILED" => "Needs You",
        "READY" => "Ready for Review",
        "ENDED" => "Ended",
        "WORKING" => "Working",
        "STALE" => "Other Sessions",
        _ => "Other Sessions"
    };

    public static IEnumerable<AttentionRequest> CurrentRequests(SessionState session) =>
        session.Requests.Where(r => !r.Earlier);

    public static DateTimeOffset AgeAnchor(SessionState session)
    {
        var current = CurrentRequests(session).OrderBy(r => r.At).FirstOrDefault();
        if (current is not null)
            return current.At;
        if (session.Permissions.Count > 0)
            return session.Permissions.Min(p => p.At);
        return session.LastReport;
    }

    public static string SummaryLine(SessionState session)
    {
        var request = CurrentRequests(session).OrderByDescending(r => r.Blocking).ThenBy(r => r.At).FirstOrDefault();
        if (request is not null)
            return request.Question;
        if (session.Permissions.Count > 0)
            return session.Permissions[0].Message;
        if (!session.Working && IsToolMessage(session.Message))
            return session.Task ?? DisplayName(session);
        return session.Message ?? session.Task ?? DisplayName(session);
    }

    // What the agent is working on; empty when the name already says it.
    public static string TaskLine(SessionState session) =>
        string.IsNullOrWhiteSpace(session.Task) || string.Equals(session.Task, DisplayName(session), StringComparison.Ordinal)
            ? ""
            : session.Task;

    // What is happening now: the question, the approval, or the latest status or tool; never the task.
    public static string NowLine(SessionState session)
    {
        var request = CurrentRequests(session).OrderByDescending(r => r.Blocking).ThenBy(r => r.At).FirstOrDefault();
        if (request is not null)
            return request.Question;
        if (session.Permissions.Count > 0)
            return session.Permissions[0].Message;
        if (!session.Working && IsToolMessage(session.Message))
            return "";
        var message = session.Message ?? "";
        return string.Equals(message, session.Task, StringComparison.Ordinal)
            || string.Equals(message, DisplayName(session), StringComparison.Ordinal)
            ? ""
            : message;
    }

    public static string DisplayName(SessionState session) =>
        session.ConversationName ?? session.Name ?? session.Task
        ?? (IsSubagent(session) ? session.AgentType ?? "subagent" : null)
        ?? session.Project ?? session.Client ?? session.SessionId;

    // "sub of Mary Lamb · slot 2": which agent a subagent works for.
    public static string ParentLine(SessionState session)
    {
        var parent = session.ParentName ?? "another agent";
        return session.ParentSlot > 0 ? $"sub of {parent} · slot {session.ParentSlot}" : $"sub of {parent}";
    }

    // Jump and link need a pane; a subagent runs in its parent's pane and has none of its own.
    public static bool HasOwnPane([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] SessionState? session) => session is not null && !IsSubagent(session);

    static void ApplyAliases(BoardStore store, List<BoardEvent> events)
    {
        var aliases = store.ReadAliases();
        foreach (var ev in events)
        {
            if (aliases.Events.TryGetValue(ev.EventId, out var sessionId) && !string.IsNullOrWhiteSpace(sessionId))
                ev.SessionId = sessionId;
        }

        PairUnmatchedMcp(events);
    }

    // An MCP report goes to the agent whose board-tool hook ran within 2 seconds of it. Grok starts one
    // `board mcp` process for each Grok process: the agent and its subagents. So when the clear matches
    // of an MCP session all belong to one Grok agent's family, that agent owns the session. Its reports
    // that match several agents go to the candidate in that family, and reports with no hook nearby go to
    // the owner. Codex shares one MCP process across threads, so a Codex agent never owns an MCP session.
    static void PairUnmatchedMcp(List<BoardEvent> events)
    {
        var hooks = events.Where(IsBoardToolHook).ToList();
        if (hooks.Count == 0)
            return;

        var parentOf = new Dictionary<string, string>(StringComparer.Ordinal);
        var grok = new HashSet<string>(StringComparer.Ordinal);
        foreach (var ev in events)
        {
            if (ev.Via == "hook:grok")
                grok.Add(ev.SessionId);
            if (!string.IsNullOrWhiteSpace(ev.Data.ParentSessionId) && ev.Data.ParentSessionId != ev.SessionId)
                parentOf[ev.SessionId] = ev.Data.ParentSessionId;
        }

        string Root(string session)
        {
            for (var depth = 0; depth < 16 && parentOf.TryGetValue(session, out var parent); depth++)
                session = parent;
            return session;
        }

        var reports = events.Where(e => e.Via == "mcp").ToList();
        var candidates = reports.Select(ev => hooks
            .Where(h => Math.Abs((h.At - ev.At).TotalSeconds) <= 2)
            .Select(h => h.SessionId)
            .Distinct(StringComparer.Ordinal)
            .ToList()).ToList();

        var owners = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var group in reports.Select((ev, i) => (ev.SessionId, Matches: candidates[i]))
                     .Where(x => x.Matches.Count == 1)
                     .GroupBy(x => x.SessionId, StringComparer.Ordinal))
        {
            var roots = group.Select(x => Root(x.Matches[0])).Distinct(StringComparer.Ordinal).ToList();
            if (roots.Count == 1 && grok.Contains(roots[0]))
                owners[group.Key] = roots[0];
        }

        for (var i = 0; i < reports.Count; i++)
        {
            var ev = reports[i];
            var matches = candidates[i];
            if (matches.Count == 1)
            {
                ev.SessionId = matches[0];
                continue;
            }

            if (!owners.TryGetValue(ev.SessionId, out var owner))
                continue;
            var family = matches.Where(m => Root(m) == owner).ToList();
            ev.SessionId = family.Count == 1 ? family[0] : owner;
        }
    }

    static bool IsBoardToolHook(BoardEvent ev)
    {
        if (ev.Kind is not ("tool.started" or "tool.finished"))
            return false;
        var name = ev.Data.ToolName ?? "";
        return name.Contains("check_in", StringComparison.Ordinal)
            || name.Contains("update_status", StringComparison.Ordinal)
            || name.Contains("set_progress", StringComparison.Ordinal)
            || name.Contains("request_attention", StringComparison.Ordinal)
            || name.Contains("complete", StringComparison.Ordinal)
            || name.Contains("check_out", StringComparison.Ordinal);
    }

    static string PreferClient(string? current, string incoming)
    {
        if (string.Equals(current, "grok", StringComparison.Ordinal) || string.Equals(incoming, "grok", StringComparison.Ordinal))
            return "grok";
        if (string.Equals(current, "codex", StringComparison.Ordinal) || string.Equals(incoming, "codex", StringComparison.Ordinal))
            return "codex";
        return incoming;
    }

    static void ResetWork(SessionState session)
    {
        session.ProgressCurrent = null;
        session.ProgressTotal = null;
        session.ProgressUnits = null;
        session.Completed = false;
        session.Failed = false;
        session.Message = null;
    }

    const string ToolQuestionId = "tool-question";

    // Codex asks with request_user_input or request_user_input_async; Claude asks with AskUserQuestion.
    public static bool IsQuestionTool(string? name) =>
        name is not null
        && (name.Contains("request_user_input", StringComparison.Ordinal) || name == "AskUserQuestion");

    static void AskToolQuestion(SessionState session, BoardEventData d, DateTimeOffset at) =>
        UpsertRequest(session, new BoardEventData
        {
            RequestId = ToolQuestionId,
            Question = string.IsNullOrWhiteSpace(d.Question) ? "Answer the question in the terminal" : d.Question,
            Blocking = false
        }, at);

    static void EndToolQuestions(SessionState session)
    {
        foreach (var request in session.Requests.Where(r => r.RequestId == ToolQuestionId))
            request.Earlier = true;
    }

    static void ResumeWork(SessionState session)
    {
        session.Working = true;
        session.Closed = false;
        session.Completed = false;
        session.Failed = false;
    }

    public static bool IsSubagent(SessionState session) =>
        !string.IsNullOrWhiteSpace(session.ParentSessionId)
        && !string.Equals(session.ParentSessionId, session.SessionId, StringComparison.Ordinal);

    static void MarkReady(SessionState session, DateTimeOffset at)
    {
        session.Completed = true;
        session.Failed = false;
        session.Working = false;
        session.OutcomeAt = at;
    }

    static bool ReadyExpired(SessionState session)
    {
        var at = session.OutcomeAt ?? session.LastReport;
        return DateTimeOffset.UtcNow - at >= TimeSpan.FromMinutes(20);
    }

    static void ClearFinishedTool(SessionState session, string? toolName)
    {
        if (string.IsNullOrWhiteSpace(toolName))
        {
            ClearToolMessage(session);
            return;
        }

        if (string.Equals(session.Message, $"Running {toolName}", StringComparison.Ordinal))
            session.Message = null;
    }

    static void ClearToolMessage(SessionState session)
    {
        if (IsToolMessage(session.Message))
            session.Message = null;
    }

    static bool IsToolMessage(string? message) =>
        !string.IsNullOrWhiteSpace(message) && message.StartsWith("Running ", StringComparison.Ordinal);

    static void UpsertRequest(SessionState session, BoardEventData d, DateTimeOffset at)
    {
        var id = d.RequestId ?? Guid.NewGuid().ToString("n");
        var existing = session.Requests.FirstOrDefault(r => r.RequestId == id);
        if (existing is null)
        {
            session.Requests.Add(new AttentionRequest
            {
                RequestId = id,
                Question = d.Question ?? "",
                Recommendation = d.Recommendation,
                Blocking = d.Blocking ?? true,
                Earlier = false,
                At = at
            });
            return;
        }

        existing.Question = d.Question ?? existing.Question;
        existing.Recommendation = d.Recommendation ?? existing.Recommendation;
        if (existing.Earlier)
        {
            existing.Earlier = false;
            existing.At = at;
            existing.Blocking = d.Blocking ?? existing.Blocking;
        }
    }

    static void Resolve(SessionState session, string? requestId)
    {
        if (string.IsNullOrWhiteSpace(requestId))
            return;
        session.Requests.RemoveAll(r => r.RequestId == requestId);
    }

    static void ClearAnonymousPermissions(SessionState session) =>
        session.Permissions.RemoveAll(p => string.IsNullOrWhiteSpace(p.ToolUseId) && string.IsNullOrWhiteSpace(p.ToolName));

    static void ClearPermission(SessionState session, string? toolUseId, string? toolName)
    {
        if (!string.IsNullOrWhiteSpace(toolUseId))
        {
            session.Permissions.RemoveAll(p =>
                p.ToolUseId == toolUseId
                || (string.IsNullOrWhiteSpace(p.ToolUseId)
                    && !string.IsNullOrWhiteSpace(toolName)
                    && p.ToolName == toolName));
            return;
        }

        if (!string.IsNullOrWhiteSpace(toolName))
            session.Permissions.RemoveAll(p => p.ToolName == toolName);
        else if (session.Permissions.Count > 0)
            session.Permissions.RemoveAt(0);
    }

    static void ClearTurnPermissions(SessionState session, string? turnId)
    {
        if (string.IsNullOrWhiteSpace(turnId))
            session.Permissions.Clear();
        else
            session.Permissions.RemoveAll(p => p.TurnId is null || p.TurnId == turnId);
    }

    static void ApplyNotification(SessionState session, BoardEventData d, DateTimeOffset at)
    {
        var type = d.NotificationType ?? "";
        if (type is "permission_prompt" or "permission" or "agent_needs_input")
        {
            session.Working = false;
            session.Permissions.Add(new PermissionWait
            {
                Message = d.Message ?? "Permission needed",
                TurnId = d.TurnId ?? session.CurrentTurnId,
                At = at
            });
            return;
        }

        if (type is "idle_prompt")
        {
            MarkReady(session, at);
            ClearToolMessage(session);
            return;
        }

        if (type is "input")
        {
            var id = string.IsNullOrWhiteSpace(d.RequestId) ? "input" : d.RequestId;
            UpsertRequest(session, new BoardEventData
            {
                RequestId = id,
                Question = d.Message ?? d.Question ?? "Input needed",
                Blocking = false
            }, at);
        }
    }

    static bool IsCurrentTurn(SessionState session, string? turnId) =>
        string.IsNullOrWhiteSpace(turnId)
        || string.IsNullOrWhiteSpace(session.CurrentTurnId)
        || string.Equals(session.CurrentTurnId, turnId, StringComparison.Ordinal);
}
