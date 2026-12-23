using System.Text;

namespace Switcher;

internal enum ContextLayout
{
    Automatic,
    Russian,
    English,
}

internal sealed record ApplicationLayoutRule(string ProcessName, ContextLayout Layout)
{
    public static List<ApplicationLayoutRule> Parse(IEnumerable<string> lines)
    {
        var result = new Dictionary<string, ApplicationLayoutRule>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in lines)
        {
            var parts = raw.Split('=', 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2 || parts[0].Length == 0)
            {
                continue;
            }

            var process = Path.GetFileName(parts[0]);
            if (process.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                process = process[..^4];
            }

            if (string.IsNullOrWhiteSpace(process) || process.Any(char.IsControl))
            {
                continue;
            }

            ContextLayout? layout = parts[1].ToUpperInvariant() switch
            {
                "RU" or "RUSSIAN" or "РУ" => ContextLayout.Russian,
                "EN" or "ENGLISH" or "АНГЛ" => ContextLayout.English,
                "AUTO" or "AUTOMATIC" or "АВТО" => ContextLayout.Automatic,
                _ => null,
            };
            if (layout is not null)
            {
                result[process] = new ApplicationLayoutRule(process, layout.Value);
            }
        }

        return result.Values.OrderBy(rule => rule.ProcessName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public override string ToString() => $"{ProcessName}={(Layout == ContextLayout.Russian ? "RU" : Layout == ContextLayout.English ? "EN" : "AUTO")}";
}

internal sealed record SnippetRule(string Trigger, string Replacement)
{
    public bool Enabled { get; set; } = true;
    public static List<SnippetRule> Parse(IEnumerable<string> lines)
    {
        var result = new Dictionary<string, SnippetRule>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            var disabled = line.StartsWith("# ", StringComparison.Ordinal);
            var parts = (disabled ? line[2..] : line).Split("=>", 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2 || !IsValidTrigger(parts[0]))
            {
                continue;
            }

            var replacement = Unescape(parts[1]);
            if (IsValidReplacement(replacement))
            {
                result[parts[0]] = new SnippetRule(parts[0], replacement) { Enabled = !disabled };
            }
        }

        return result.Values.OrderBy(rule => rule.Trigger, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static bool IsValidTrigger(string? value) => AutoReplacementRule.IsValidText(value)
        && !value!.Contains("=>", StringComparison.Ordinal);

    public static bool IsValidReplacement(string? value) => value is { Length: > 0 and <= 4000 }
        && !value.Any(ch => char.IsControl(ch) && ch is not ('\r' or '\n' or '\t'));

    public override string ToString() => $"{(Enabled ? "" : "# ")}{Trigger} => {Escape(Replacement)}";

    private static string Escape(string value) => value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\r", "\\r", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal).Replace("\t", "\\t", StringComparison.Ordinal);

    private static string Unescape(string value)
    {
        var result = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] != '\\' || i + 1 >= value.Length || value[i + 1] is not ('n' or 'r' or 't' or '\\'))
            {
                result.Append(value[i]);
                continue;
            }

            result.Append(value[++i] switch
            {
                'n' => '\n',
                'r' => '\r',
                't' => '\t',
                '\\' => '\\',
                var ch => ch,
            });
        }

        return result.ToString();
    }
}

internal static class FeaturePackSelfTests
{
    public static void Run(List<string> failures)
    {
        var rules = ApplicationLayoutRule.Parse(["chrome=EN", "telegram = RU", "bad"]);
        if (rules.Count != 2 || rules.Single(rule => rule.ProcessName == "chrome").Layout != ContextLayout.English)
        {
            failures.Add("FEATURE PACK: application layout rules parsing failed");
        }

        var snippets = SnippetRule.Parse(["sig => Best regards,\\nAlex", "broken"]);
        if (snippets.Count != 1 || snippets[0].Replacement != "Best regards,\nAlex")
        {
            failures.Add("FEATURE PACK: snippet parsing failed");
        }

        var dotted = ApplicationLayoutRule.Parse([@"C:\Apps\Editor.Pro.EXE=EN", "broken=unknown", ".exe=RU"]);
        if (dotted.Count != 1 || dotted[0].ProcessName != "Editor.Pro"
            || !ApplicationLayoutRule.Parse([dotted[0].ToString()]).SequenceEqual(dotted))
        {
            failures.Add("APPLICATION RULES: a dotted process name changed after saving");
        }

        var disabled = new SnippetRule("path", "C:\\Users\\Alex\n\tfile") { Enabled = false };
        var restored = SnippetRule.Parse([disabled.ToString(), "bad => \0", "err => \u001B"]);
        if (restored.Count != 1 || restored[0] != disabled
            || SnippetRule.Parse([@"path => C:\Users\Alex"]).SingleOrDefault()?.Replacement != @"C:\Users\Alex")
        {
            failures.Add("SNIPPETS: lost disabled status, changed a path or accepted control characters");
        }

        var imported = ListImportParser.Parse("# ignore, these;too\r\na,b # comment,c\nA\tтест // skip;another");
        if (!imported.SequenceEqual(["a", "b", "тест"]))
        {
            failures.Add("LIST IMPORT: comments containing separators leaked into the result");
        }

        CheckReplacementRules(failures);
        CheckSelection(failures);
    }

    private static void CheckReplacementRules(List<string> failures)
    {
        var rules = AutoReplacementRule.Normalize([
            null!,
            new AutoReplacementRule { Original = null!, Corrected = "hello" },
            new AutoReplacementRule { Original = "bad", Corrected = "\0" },
            new AutoReplacementRule { Original = "GHBDTN", Corrected = "старое" },
            new AutoReplacementRule { Original = "ghbdtn", Corrected = "привет", Enabled = false },
            new AutoReplacementRule { Original = "руддщ", Corrected = "hello" },
        ]);
        var settings = new AppSettings { CustomAutoReplacements = rules };
        if (rules.Count != 2 || TextHeuristics.TryAutoCorrect("Ghbdtn", settings, out _)
            || AutoReplacementRule.AddOrUpdate(rules, "ghbdtn", "привет", learned: true)
            || !AutoReplacementRule.AddOrUpdate(rules, "ghbdtn", "привет", learned: false)
            || !TextHeuristics.TryAutoCorrect("Ghbdtn", settings, out var title) || title.Text != "Привет"
            || !TextHeuristics.TryAutoCorrect("РУДДЩ", settings, out var caps) || caps.Text != "HELLO")
        {
            failures.Add("REPLACEMENTS: disabled rules, re-enabling or case preservation failed");
        }

        if (!AutoReplacementRule.AddOrUpdate(rules, "test", "тест", learned: false)
            || AutoReplacementRule.AddOrUpdate(rules, "test", "еуые", learned: true)
            || !TextHeuristics.TryAutoCorrect("test", settings, out var added) || added.Text != "тест"
            || !AutoReplacementRule.AddOrUpdate(rules, "test", "другое", learned: false)
            || !TextHeuristics.TryAutoCorrect("test", settings, out var changed) || changed.Text != "другое")
        {
            failures.Add("REPLACEMENTS: index stale after edit or explicit rule overwritten by learning");
        }

        settings.CustomNeverCorrectWords.Add("test");
        if (TextHeuristics.TryAutoCorrect("TEST", settings, out _))
        {
            failures.Add("REPLACEMENTS: exact rule bypassed the never-correct list");
        }
    }

    private static void CheckSelection(List<string> failures)
    {
        if (!TextHeuristics.TryConvertText("Ghbdtn, vbh!", out var ru) || ru.Text != "Привет, мир!"
            || !TextHeuristics.TryConvertText("Руддщ, цщкдв!", out var en) || en.Text != "Hello, world!"
            || TextHeuristics.TryConvertText("Привет, world!", out _)
            || TextHeuristics.TryConvertText("123, ;", out _))
        {
            failures.Add("SELECTION: wrong punctuation or mixed-script handling");
        }
    }
}
