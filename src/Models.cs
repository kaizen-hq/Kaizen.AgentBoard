internal sealed class BoardEvent
{
    public int V { get; set; } = 1;
    public string SessionId { get; set; } = "";
    public string EventId { get; set; } = "";
    public DateTimeOffset At { get; set; }
    public string Via { get; set; } = "";
    public string Kind { get; set; } = "";
    public BoardEventData Data { get; set; } = new();
}

internal sealed class BoardEventData
{
    public string? Name { get; set; }
    public string? Task { get; set; }
    public string? Project { get; set; }
    public string? Client { get; set; }
    public string? Message { get; set; }
    public string? Question { get; set; }
    public string? Recommendation { get; set; }
    public bool? Blocking { get; set; }
    public string? RequestId { get; set; }
    public string? ResolvedRequestId { get; set; }
    public double? Current { get; set; }
    public double? Total { get; set; }
    public string? Units { get; set; }
    public bool? Ok { get; set; }
    public string? Summary { get; set; }
    public string? TurnId { get; set; }
    public string? ToolName { get; set; }
    public string? ToolUseId { get; set; }
    public string? ParentSessionId { get; set; }
    public string? AgentId { get; set; }
    public string? AgentType { get; set; }
    public bool? AutoReview { get; set; }
    public string? NotificationType { get; set; }
    public string? Cwd { get; set; }
}

internal sealed class SlotFile
{
    public int NextSlot { get; set; } = 1;
    public Dictionary<string, int> Slots { get; set; } = new(StringComparer.Ordinal);
    public List<string> Unslotted { get; set; } = [];
}

internal sealed class LocationFile
{
    public Dictionary<string, SavedLocation> Locations { get; set; } = new(StringComparer.Ordinal);
}

internal sealed class AliasFile
{
    public Dictionary<string, string> Events { get; set; } = new(StringComparer.Ordinal);
}

internal sealed class SavedLocation
{
    public string Host { get; set; } = "";
    public string? Device { get; set; }
    public string? TerminalId { get; set; }
    public int? Pid { get; set; }
    public DateTimeOffset? ProcessStart { get; set; }
    public string? Title { get; set; }
}

internal sealed class UiPrefs
{
    public string View { get; set; } = "cards";
    public string Mode { get; set; } = "stable";
    public int Columns { get; set; }
}

internal sealed class BoardSnapshot
{
    public int V { get; set; } = 1;
    public DateTimeOffset At { get; set; }
    public List<SnapshotSession> Sessions { get; set; } = [];
}

internal sealed class SnapshotSession
{
    public int Slot { get; set; }
    public string SessionId { get; set; } = "";
    public string State { get; set; } = "";
    public string Label { get; set; } = "";
    public string? Name { get; set; }
    public string? Client { get; set; }
    public string? Task { get; set; }
    public string? Project { get; set; }
    public string? Message { get; set; }
    public string? ParentSessionId { get; set; }
    public int? ParentSlot { get; set; }
    public SnapshotProgress? Progress { get; set; }
    public List<SnapshotRequest> Requests { get; set; } = [];
    public string? Outcome { get; set; }
    public SnapshotDestination? Destination { get; set; }
    public DateTimeOffset LastReport { get; set; }
}

internal sealed class SnapshotRequest
{
    public string RequestId { get; set; } = "";
    public string Question { get; set; } = "";
    public string? Recommendation { get; set; }
    public bool Blocking { get; set; }
    public bool Earlier { get; set; }
    public DateTimeOffset At { get; set; }
}

internal sealed class SnapshotProgress
{
    public double Current { get; set; }
    public double? Total { get; set; }
    public string? Units { get; set; }
}

internal sealed class SnapshotDestination
{
    public string Host { get; set; } = "";
    public string? Device { get; set; }
    public string? TerminalId { get; set; }
}
