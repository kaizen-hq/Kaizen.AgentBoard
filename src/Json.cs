using System.Text.Json;
using System.Text.Json.Serialization;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = true)]
[JsonSerializable(typeof(BoardEvent))]
[JsonSerializable(typeof(BoardEventData))]
[JsonSerializable(typeof(SlotFile))]
[JsonSerializable(typeof(LocationFile))]
[JsonSerializable(typeof(AliasFile))]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(UiPrefs))]
[JsonSerializable(typeof(BoardSnapshot))]
[JsonSerializable(typeof(SnapshotSession))]
[JsonSerializable(typeof(SnapshotRequest))]
[JsonSerializable(typeof(SnapshotProgress))]
[JsonSerializable(typeof(SnapshotDestination))]
[JsonSerializable(typeof(List<SnapshotSession>))]
[JsonSerializable(typeof(List<SnapshotRequest>))]
[JsonSerializable(typeof(Dictionary<string, int>))]
[JsonSerializable(typeof(Dictionary<string, SavedLocation>))]
internal partial class BoardJsonContext : JsonSerializerContext;

internal static class BoardJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        TypeInfoResolver = BoardJsonContext.Default,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static string Serialize<T>(T value) =>
        JsonSerializer.Serialize(value, typeof(T), BoardJsonContext.Default);

    static readonly JsonSerializerOptions LineOptions = new(Options) { WriteIndented = false };

    // One line of NDJSON: compact, so the event has no line break of its own.
    public static string SerializeLine<T>(T value) =>
        JsonSerializer.Serialize(value, (System.Text.Json.Serialization.Metadata.JsonTypeInfo<T>)LineOptions.GetTypeInfo(typeof(T)));

    public static T? Deserialize<T>(string json) =>
        (T?)JsonSerializer.Deserialize(json, typeof(T), BoardJsonContext.Default);
}
