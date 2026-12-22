internal static class BoardVersion
{
    public static string Value { get; } = Read();

    static string Read()
    {
        using var stream = typeof(BoardVersion).Assembly.GetManifestResourceStream("VERSION")
            ?? throw new InvalidOperationException("VERSION was not built into board.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Trim();
    }
}
