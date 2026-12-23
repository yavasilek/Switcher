namespace Switcher;

internal sealed record CorrectionHistoryItem
{
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public string Kind { get; set; } = "";
    public string Original { get; set; } = "";
    public string Corrected { get; set; } = "";

    public override string ToString()
    {
        return $"{Timestamp:HH:mm:ss} {Kind}: {Original} -> {Corrected}";
    }
}

internal sealed record DecisionLogItem
{
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public string Kind { get; set; } = "";
    public string Original { get; set; } = "";
    public string Corrected { get; set; } = "";
    public string Reason { get; set; } = "";
    public bool Applied { get; set; }

    public override string ToString()
    {
        var action = Applied ? "исправлено" : "не изменено";
        var pair = string.IsNullOrWhiteSpace(Corrected)
            ? Original
            : Applied
                ? $"{Original} -> {Corrected}"
                : $"{Original} [кандидат: {Corrected}]";
        return $"{Timestamp:HH:mm:ss} {Kind} ({action}): {pair}. {Reason}";
    }
}

internal static class ListImportParser
{
    public static List<string> Parse(string text)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var reader = new StringReader(text);
        while (reader.ReadLine() is { } line)
        {
            var hash = line.IndexOf('#');
            var slash = line.IndexOf("//", StringComparison.Ordinal);
            var end = hash < 0 ? slash : slash < 0 ? hash : Math.Min(hash, slash);
            var content = end < 0 ? line.AsSpan() : line.AsSpan(0, end);
            foreach (var range in content.SplitAny("\t,;"))
            {
                var value = content[range].Trim();
                if (value.IsEmpty)
                {
                    continue;
                }

                var entry = value.ToString();
                if (seen.Add(entry))
                {
                    result.Add(entry);
                }
            }
        }

        return result;
    }
}
