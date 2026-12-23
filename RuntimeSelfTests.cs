namespace Switcher;

internal static class RuntimeSelfTests
{
    public static void Run(List<string> failures)
    {
        var focus = new ForegroundFocusKey(10, 11);
        if (!focus.Matches(focus) || focus.Matches(new(10, 12)) || focus.Matches(new(20, 11)) ||
            default(ForegroundFocusKey).Matches(default))
        {
            failures.Add("INPUT: correction target must keep the same window and focused control");
        }

        var directory = Directory.CreateTempSubdirectory("SwitcherTests-");
        var path = Path.Combine(directory.FullName, "settings.json");
        try
        {
            var settings = new AppSettings
            {
                StartWithWindows = true,
                LastUpdateCheckUtc = DateTime.UtcNow,
                LastUpdateCheckMessage = "network-marker",
                LastAvailableUpdatePageUrl = "private-page",
                History = [new() { Original = "history-marker" }],
                DecisionLog = [new() { Original = "decision-marker" }],
                CustomEnglishWords = ["word"],
            };
            SettingsStore.SaveToFile(settings, path);
            var json = File.ReadAllText(path);
            if (json.Contains("history-marker") || json.Contains("decision-marker") ||
                settings.History.Count != 1 || settings.DecisionLog.Count != 1)
            {
                failures.Add("PRIVACY: session history was persisted or cleared");
            }

            SettingsStore.SaveToFile(SettingsStore.ForTransfer(settings), path);
            var exported = SettingsStore.LoadFromFile(path);
            if (exported.StartWithWindows || exported.LastUpdateCheckUtc != null ||
                exported.LastUpdateCheckMessage != "" || exported.LastAvailableUpdatePageUrl != "" ||
                !settings.StartWithWindows || exported.CustomEnglishWords.Single() != "word")
            {
                failures.Add("EXPORT: transferred local state or mutated live settings");
            }

            // A failed replacement must not corrupt the last working copy.
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                try
                {
                    SettingsStore.SaveToFile(settings, path);
                    failures.Add("SETTINGS: unexpectedly replaced a locked file");
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            if (SettingsStore.LoadFromFile(path).StartWithWindows || directory.GetFiles().Length != 1)
            {
                failures.Add("SETTINGS: write failure changed the target or left a temporary file");
            }

            File.WriteAllText(path, """
                {"AutoSwitch":true,"CustomRussianWords":[null," слово ","слово"],
                 "ExcludedProcesses":["my.app.exe",null],"ApplicationLayoutRules":[null,{}],
                 "CustomAutoReplacements":[null,{}],"Snippets":[null,{},{"Trigger":"sig","Replacement":null}],
                 "History":[null],"DecisionLog":[null],"ConvertRecentWordCount":500,
                 "CorrectionProfile":999,"ConvertWordHotkey":null}
                """);
            var parsed = SettingsStore.LoadFromFile(path);
            if (parsed.CustomRussianWords.Single() != "слово" || parsed.ExcludedProcesses.Single() != "my.app" ||
                parsed.ApplicationLayoutRules.Count != 0 || parsed.Snippets.Count != 0 || parsed.History.Count != 0 ||
                parsed.DecisionLog.Count != 0 || parsed.ConvertRecentWordCount != 20 ||
                parsed.CorrectionProfile != CorrectionProfile.Balanced || !parsed.ConvertWordHotkey.IsUsable)
            {
                failures.Add("IMPORT: invalid values or duplicate terms survived normalization");
            }

            File.WriteAllText(path, """{"unrelated":true}""");
            ExpectInvalidFile(path, failures);
            using (var file = File.OpenWrite(path))
            {
                file.SetLength(SettingsStore.MaxBytes + 1);
            }
            ExpectInvalidFile(path, failures);
        }
        catch (Exception ex)
        {
            failures.Add($"RUNTIME: {ex.GetType().Name} {ex.Message}");
        }
        finally
        {
            File.Delete(path);
            if (!directory.EnumerateFileSystemInfos().Any())
            {
                directory.Delete();
            }
        }
    }

    private static void ExpectInvalidFile(string path, List<string> failures)
    {
        try
        {
            SettingsStore.LoadFromFile(path);
            failures.Add("IMPORT: accepted unrelated or oversized data");
        }
        catch (InvalidDataException) { }
    }
}
