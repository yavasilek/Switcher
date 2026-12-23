using System.Runtime.InteropServices;
using System.Text;

namespace Switcher;

internal static class SelfTest
{
    public static int Run()
    {
        var failures = new List<string>();
        CheckAuto(failures, "ghbdtn", "привет");
        CheckAuto(failures, "руддщ", "hello");
        CheckAuto(failures, "ntcn", "тест");
        CheckAuto(failures, "ьн", "my");
        CheckAuto(failures, "рш", "hi");
        CheckAuto(failures, "yf", "на");
        CheckAuto(failures, "yt", "не");
        CheckAuto(failures, "vs", "мы");
        CheckAuto(failures, "jy", "он");
        CheckAuto(failures, "фт", "an");
        CheckAuto(failures, "ща", "of");
        CheckAuto(failures, "ше", "it");
        CheckAuto(failures, "цу", "we");
        CheckAuto(failures, "rjhbljh", "коридор");
        CheckAuto(failures, "rjvyfnf", "комната");
        CheckAuto(failures, "сщккшвщк", "corridor");
        CheckAuto(failures, "rjhbljhysq", "коридорный");
        CheckAuto(failures, "сщккшвщкы", "corridors");
        CheckAuto(failures, "vfufpby", "магазин");
        CheckAuto(failures, "вудшмукн", "delivery");
        CheckCustomAuto(failures);
        CheckExactAutoReplacement(failures);
        CheckTextConversion(failures, "ghbdtn vbh", "привет мир");
        CheckTextConversion(failures, "руддщ цщкдв", "hello world");
        CheckTextConversion(failures, "rjhbljh ", "коридор ");
        CheckManual(failures, "vtyz", "меня");
        CheckManual(failures, "сщву", "code");
        CheckManual(failures, ",kbyxbr", "блинчик");
        CheckTextConversion(failures, ",kbyxbr ", "блинчик ");
        CheckTextConversion(failures, ".kbyxbr ", ".линчик ");
        CheckNoAuto(failures, "test");
        CheckNoAuto(failures, "code");
        CheckNoAuto(failures, "qwerty");
        CheckNoAuto(failures, "asdfgh");
        CheckNoAuto(failures, "на");
        CheckNoAuto(failures, "не");
        CheckNoAuto(failures, "он");
        CheckNoAuto(failures, "an");
        CheckNoAuto(failures, "of");
        CheckNoAuto(failures, "to");
        CheckNeverCorrect(failures);
        CheckDefaultReplacements(failures);
        CheckSettingsRoundTrip(failures);
        CheckListImportParser(failures);
        CheckPasswordDetectionFormatting(failures);
        CheckInputSize(failures);
        CheckInputSenderModifierRelease(failures);
        CheckDownloadProgress(failures);
        UpdateSelfTests.Run(failures);
        RuntimeSelfTests.Run(failures);
        FeaturePackSelfTests.Run(failures);
        CheckDecisionLogFormatting(failures);
        CheckLatinPreferredFields(failures);

        if (failures.Count == 0)
        {
            return 0;
        }

        var logPath = Path.Combine(Path.GetTempPath(), "Switcher.selftest.log");
        File.WriteAllLines(logPath, failures, Encoding.UTF8);
        return 1;
    }

    private static void CheckAuto(List<string> failures, string input, string expected)
    {
        if (!TextHeuristics.TryAutoCorrect(input, new AppSettings(), out var correction) || correction.Text != expected)
        {
            failures.Add($"AUTO {input}: expected {expected}, actual {correction?.Text ?? "<none>"}");
        }
    }

    private static void CheckDecisionLogFormatting(List<string> failures)
    {
        var text = new DecisionLogItem
        {
            Original = "по",
            Corrected = "gj",
            Reason = "исходное слово уже похоже на известное слово",
            Applied = false,
        }.ToString();
        if (!text.Contains("не изменено", StringComparison.Ordinal)
            || !text.Contains("кандидат: gj", StringComparison.Ordinal)
            || text.Contains("по -> gj", StringComparison.Ordinal))
        {
            failures.Add("DECISION LOG: skipped candidate looks like an applied correction");
        }
    }

    private static void CheckLatinPreferredFields(List<string> failures)
    {
        if (!NativeMethods.IsLatinPreferredMetadata("Address and search bar omnibox")
            || !NativeMethods.IsLatinPreferredMetadata("Email address")
            || NativeMethods.IsLatinPreferredMetadata("Поиск по сайту")
            || NativeMethods.IsLatinPreferredMetadata("Search products")
            || NativeMethods.IsLatinPreferredMetadata("Адрес доставки")
            || NativeMethods.IsLatinPreferredMetadata("Почтовый индекс")
            || NativeMethods.IsLatinPreferredMetadata("Shipping address")
            || !NativeMethods.IsLatinPreferredMetadata("Адресная строка"))
        {
            failures.Add("CONTEXT FIELDS: site search must not force the English layout");
        }
    }

    private static void CheckCustomAuto(List<string> failures)
    {
        var settings = new AppSettings
        {
            CustomEnglishWords = ["codex"],
        };

        if (!TextHeuristics.TryAutoCorrect("сщвуч", settings, out var correction) || correction.Text != "codex")
        {
            failures.Add($"CUSTOM сщвуч: expected codex, actual {correction?.Text ?? "<none>"}");
        }
    }

    private static void CheckExactAutoReplacement(List<string> failures)
    {
        var settings = new AppSettings
        {
            CustomAutoReplacements =
            [
                new AutoReplacementRule { Original = "test", Corrected = "тест" },
                new AutoReplacementRule { Original = "зкщпкфь", Corrected = "program" },
            ],
        };

        if (!TextHeuristics.TryAutoCorrect("test", settings, out var latinCorrection) || latinCorrection.Text != "тест")
        {
            failures.Add($"EXACT test: expected тест, actual {latinCorrection?.Text ?? "<none>"}");
        }

        if (!TextHeuristics.TryAutoCorrect("зкщпкфь", settings, out var cyrillicCorrection) || cyrillicCorrection.Text != "program")
        {
            failures.Add($"EXACT зкщпкфь: expected program, actual {cyrillicCorrection?.Text ?? "<none>"}");
        }
    }

    private static void CheckTextConversion(List<string> failures, string input, string expected)
    {
        if (!TextHeuristics.TryConvertText(input, out var correction) || correction.Text != expected)
        {
            failures.Add($"TEXT {input}: expected {expected}, actual {correction?.Text ?? "<none>"}");
        }
    }

    private static void CheckManual(List<string> failures, string input, string expected)
    {
        if (!TextHeuristics.TryConvertAny(input, out var correction) || correction.Text != expected)
        {
            failures.Add($"MANUAL {input}: expected {expected}, actual {correction?.Text ?? "<none>"}");
        }
    }

    private static void CheckNoAuto(List<string> failures, string input)
    {
        if (TextHeuristics.TryAutoCorrect(input, new AppSettings(), out var correction))
        {
            failures.Add($"NOAUTO {input}: unexpected {correction.Text}");
        }
    }

    private static void CheckNeverCorrect(List<string> failures)
    {
        var settings = new AppSettings
        {
            CustomNeverCorrectWords = ["ghbdtn"],
        };

        if (TextHeuristics.TryAutoCorrect("ghbdtn", settings, out var correction))
        {
            failures.Add($"NEVER ghbdtn: unexpected {correction.Text}");
        }
    }

    private static void CheckDefaultReplacements(List<string> failures)
    {
        var rules = AutoReplacementDefaults.Create();
        if (rules.Count < 700)
        {
            failures.Add($"DEFAULT replacements: expected at least 700 rules, actual {rules.Count}");
        }

        if (BuiltInWordBase.RussianWords.Length < 250 || BuiltInWordBase.EnglishWords.Length < 250)
        {
            failures.Add($"WORD BASE size: expected at least 250+250 words, actual {BuiltInWordBase.RussianWords.Length}+{BuiltInWordBase.EnglishWords.Length}");
        }

        if (!rules.Any(rule => rule.Original == "ghbdtn" && rule.Corrected == "привет"))
        {
            failures.Add("DEFAULT replacements: missing ghbdtn -> привет");
        }

        if (!rules.Any(rule => rule.Original == "руддщ" && rule.Corrected == "hello"))
        {
            failures.Add("DEFAULT replacements: missing руддщ -> hello");
        }

        if (!rules.Any(rule => rule.Original == "vfufpby" && rule.Corrected == "магазин"))
        {
            failures.Add("DEFAULT replacements: missing vfufpby -> магазин");
        }

        if (!rules.Any(rule => rule.Original == "вудшмукн" && rule.Corrected == "delivery"))
        {
            failures.Add("DEFAULT replacements: missing вудшмукн -> delivery");
        }

        if (!rules.Any(rule => rule.Original == "yf" && rule.Corrected == "на"))
        {
            failures.Add("DEFAULT replacements: missing yf -> на");
        }

        if (!rules.Any(rule => rule.Original == "фт" && rule.Corrected == "an"))
        {
            failures.Add("DEFAULT replacements: missing фт -> an");
        }
    }

    private static void CheckSettingsRoundTrip(List<string> failures)
    {
        var path = Path.Combine(Path.GetTempPath(), $"Switcher.settings.{Guid.NewGuid():N}.json");
        try
        {
            var settings = new AppSettings
            {
                AutoSwitch = false,
                FirstRunHintShown = true,
                CustomEnglishWords = ["codex"],
                CustomRussianWords = ["пример"],
                CustomNeverCorrectWords = ["steam"],
                AggressiveShortWords = true,
                ClipboardFallback = true,
                AutoHealKeyboardHook = true,
                IgnorePasswordFields = false,
                LearnFromManualCorrections = true,
                CorrectionProfile = CorrectionProfile.Bold,
                DarkTheme = true,
                BuiltInReplacementsVersion = AutoReplacementDefaults.Version,
                LastUpdateCheckUtc = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc),
                LastUpdateCheckFailed = true,
                LastUpdateCheckMessage = "network timeout",
                LastAvailableUpdateTagName = "v99.0.0",
                LastAvailableUpdatePageUrl = "https://github.com/yavasilek/Switcher/releases/tag/v99.0.0",
                CustomAutoReplacements = [new AutoReplacementRule { Original = "ghbdtn", Corrected = "привет", Enabled = false }],
                DecisionLog = [new DecisionLogItem { Original = "ghbdtn", Corrected = "привет", Reason = "test" }],
                ConvertWordHotkey = new HotkeyBinding { Ctrl = true, Alt = false, Key = Keys.F8 },
                EnableWindowLayoutMemory = true,
                ForceLatinInWebFields = true,
                CapsLockSwitch = true,
                ConvertRecentWordCount = 6,
                ApplicationLayoutRules = [new ApplicationLayoutRule("chrome", ContextLayout.English)],
                Snippets = [new SnippetRule("sig", "Best regards,\nAlex")],
            };

            SettingsStore.SaveToFile(settings, path);
            var loaded = SettingsStore.LoadFromFile(path);
            if (loaded.AutoSwitch || !loaded.FirstRunHintShown)
            {
                failures.Add("SETTINGS roundtrip: boolean settings were not preserved");
            }

            if (!loaded.CustomEnglishWords.Contains("codex") || !loaded.CustomRussianWords.Contains("пример"))
            {
                failures.Add("SETTINGS roundtrip: custom dictionaries were not preserved");
            }

            if (!loaded.CustomNeverCorrectWords.Contains("steam"))
            {
                failures.Add("SETTINGS roundtrip: never-correct words were not preserved");
            }

            if (!loaded.AggressiveShortWords || !loaded.ClipboardFallback || !loaded.AutoHealKeyboardHook)
            {
                failures.Add("SETTINGS roundtrip: reliability toggles were not preserved");
            }

            if (loaded.IgnorePasswordFields || loaded.CorrectionProfile != CorrectionProfile.Bold || !loaded.DarkTheme)
            {
                failures.Add("SETTINGS roundtrip: profile/theme/password settings were not preserved");
            }

            if (!loaded.LearnFromManualCorrections
                || loaded.CustomAutoReplacements.Count != 1
                || loaded.CustomAutoReplacements[0].Corrected != "привет"
                || loaded.CustomAutoReplacements[0].Enabled)
            {
                failures.Add("SETTINGS roundtrip: auto replacement rules were not preserved");
            }

            if (loaded.DecisionLog.Count != 0 || loaded.History.Count != 0)
            {
                failures.Add("SETTINGS: session text was persisted");
            }

            if (loaded.ConvertWordHotkey.Key != Keys.F8 || !loaded.ConvertWordHotkey.Ctrl || loaded.ConvertWordHotkey.Alt)
            {
                failures.Add($"SETTINGS roundtrip: hotkey was not preserved, actual {loaded.ConvertWordHotkey}");
            }

            if (!loaded.CapsLockSwitch || loaded.ConvertRecentWordCount != 6
                || loaded.ApplicationLayoutRules.SingleOrDefault()?.Layout != ContextLayout.English
                || loaded.Snippets.SingleOrDefault()?.Replacement != "Best regards,\nAlex")
            {
                failures.Add("SETTINGS roundtrip: context feature settings were not preserved");
            }

            if (loaded.LastUpdateCheckUtc != settings.LastUpdateCheckUtc
                || !loaded.LastUpdateCheckFailed
                || loaded.LastUpdateCheckMessage != "network timeout"
                || loaded.LastAvailableUpdateTagName != "v99.0.0"
                || loaded.LastAvailableUpdatePageUrl.Length == 0)
            {
                failures.Add("SETTINGS roundtrip: update check state was not preserved");
            }
        }
        catch (Exception ex)
        {
            failures.Add($"SETTINGS roundtrip: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            try
            {
                File.Delete(path);
            }
            catch
            {
                // Best effort cleanup for self-test temp file.
            }
        }
    }

    private static void CheckListImportParser(List<string> failures)
    {
        var imported = ListImportParser.Parse("""
            # comment
            привет
            hello;world
            terminal.exe,cmd
            // skip
            привет
            """);
        if (!imported.SequenceEqual(["привет", "hello", "world", "terminal.exe", "cmd"], StringComparer.OrdinalIgnoreCase))
        {
            failures.Add($"LIST import: unexpected result {string.Join(", ", imported)}");
        }
    }

    private static void CheckPasswordDetectionFormatting(List<string> failures)
    {
        var detection = new PasswordFieldDetection(true, "UI Automation IsPassword", "control=Edit", new DateTime(2026, 1, 1, 12, 30, 0));
        var text = detection.ToDiagnosticText();
        if (!text.Contains("да", StringComparison.Ordinal)
            || !text.Contains("UI Automation", StringComparison.Ordinal)
            || !text.Contains("12:30:00", StringComparison.Ordinal))
        {
            failures.Add($"PASSWORD diagnostic: unexpected text {text}");
        }
    }

    private static void CheckInputSize(List<string> failures)
    {
        var actual = Marshal.SizeOf<NativeMethods.Input>();
        var expected = Environment.Is64BitProcess ? 40 : 28;
        if (actual != expected)
        {
            failures.Add($"INPUT size: expected {expected}, actual {actual}");
        }
    }

    private static void CheckInputSenderModifierRelease(List<string> failures)
    {
        var modifiers = new[] { Keys.ControlKey, Keys.Menu };
        var releases = InputSender.BuildModifierKeyUpsForSelfTest(modifiers);
        if (releases.Length != 2
            || !InputSender.IsKeyUpInputForSelfTest(releases[0], Keys.Menu)
            || !InputSender.IsKeyUpInputForSelfTest(releases[1], Keys.ControlKey))
        {
            failures.Add("INPUT modifiers: expected Alt then Ctrl key-up before replacement");
        }

        var restores = InputSender.BuildModifierKeyDownsForSelfTest(modifiers);
        if (restores.Length != 2
            || !InputSender.IsKeyDownInputForSelfTest(restores[0], Keys.ControlKey)
            || !InputSender.IsKeyDownInputForSelfTest(restores[1], Keys.Menu))
        {
            failures.Add("INPUT modifiers: expected Ctrl then Alt key-down after replacement");
        }

        var chord = InputSender.BuildChordInputsForSelfTest([Keys.ControlKey, Keys.ShiftKey, Keys.Left]);
        if (chord.Length != 6
            || !InputSender.IsKeyDownInputForSelfTest(chord[0], Keys.ControlKey)
            || !InputSender.IsKeyDownInputForSelfTest(chord[1], Keys.ShiftKey)
            || !InputSender.IsKeyDownInputForSelfTest(chord[2], Keys.Left)
            || !InputSender.IsKeyUpInputForSelfTest(chord[3], Keys.Left)
            || !InputSender.IsKeyUpInputForSelfTest(chord[4], Keys.ShiftKey)
            || !InputSender.IsKeyUpInputForSelfTest(chord[5], Keys.ControlKey))
        {
            failures.Add("INPUT chord: expected Ctrl+Shift+Left key-down and reverse key-up");
        }
    }

    private static void CheckDownloadProgress(List<string> failures)
    {
        var half = new DownloadProgress(50, 100);
        if (half.Percent != 50 || !half.StatusText.Contains("50%", StringComparison.Ordinal))
        {
            failures.Add($"PROGRESS half: expected 50%, actual {half.Percent} / {half.StatusText}");
        }

        var unknown = new DownloadProgress(2048, null);
        if (unknown.Percent is not null || !unknown.StatusText.Contains("KB", StringComparison.Ordinal))
        {
            failures.Add($"PROGRESS unknown: expected KB text, actual {unknown.Percent} / {unknown.StatusText}");
        }
    }
}
