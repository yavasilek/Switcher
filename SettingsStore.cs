using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Switcher;

internal static class SettingsStore
{
    private static readonly string DirectoryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Switcher");

    private static readonly string SettingsPath = Path.Combine(DirectoryPath, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    internal const int MaxBytes = 16 * 1024 * 1024;

    public static AppSettings Load()
    {
        try
        {
            return LoadFromFile(SettingsPath);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return Normalize(new AppSettings());
        }
    }

    public static AppSettings LoadFromFile(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > MaxBytes)
        {
            throw new InvalidDataException("Размер файла настроек превышает 16 МБ.");
        }

        using var reader = new StreamReader(stream, new UTF8Encoding(false, true));
        using var json = JsonDocument.Parse(reader.ReadToEnd());
        if (json.RootElement.ValueKind != JsonValueKind.Object ||
            !json.RootElement.TryGetProperty(nameof(AppSettings.AutoSwitch), out _))
        {
            throw new InvalidDataException("Выберите файл настроек Switcher.");
        }
        return Normalize(json.RootElement.Deserialize<AppSettings>(JsonOptions)
            ?? throw new InvalidDataException("Файл настроек пустой или повреждён."));
    }

    public static void Save(AppSettings settings) => SaveToFile(settings, SettingsPath);

    public static AppSettings ForTransfer(AppSettings settings) => settings with
    {
        StartWithWindows = false,
        LastUpdateCheckUtc = null,
        LastUpdateCheckFailed = false,
        LastUpdateCheckMessage = "",
        LastAvailableUpdateTagName = "",
        LastAvailableUpdatePageUrl = "",
    };

    public static void SaveToFile(AppSettings settings, string path)
    {
        var target = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(directory);
        var temp = Path.Combine(directory, $".switcher-{Guid.NewGuid():N}.tmp");
        var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (stream)
            {
                JsonSerializer.Serialize(stream, settings, JsonOptions);
                if (stream.Length > MaxBytes)
                {
                    throw new InvalidDataException("Настройки превышают 16 МБ. Сократите пользовательские списки.");
                }
                stream.Flush(flushToDisk: true);
            }
            if (File.Exists(target))
            {
                File.Replace(temp, target, null);
            }
            else
            {
                File.Move(temp, target);
            }
        }
        finally
        {
            File.Delete(temp);
        }
    }

    internal static AppSettings Normalize(AppSettings settings)
    {
        settings.EnToRuSound = NormalizeSound(settings.EnToRuSound, SoundPlayerNames.Asterisk);
        settings.RuToEnSound = NormalizeSound(settings.RuToEnSound, SoundPlayerNames.Question);
        settings.ConvertWordHotkey = HotkeyBinding.Normalize(settings.ConvertWordHotkey, AppSettings.DefaultConvertWordHotkey());
        settings.ConvertSelectionHotkey = HotkeyBinding.Normalize(settings.ConvertSelectionHotkey, AppSettings.DefaultConvertSelectionHotkey());
        settings.UndoHotkey = HotkeyBinding.Normalize(settings.UndoHotkey, AppSettings.DefaultUndoHotkey());
        settings.PauseHotkey = HotkeyBinding.Normalize(settings.PauseHotkey, AppSettings.DefaultPauseHotkey());
        settings.ConvertLineHotkey = HotkeyBinding.Normalize(settings.ConvertLineHotkey, AppSettings.DefaultConvertLineHotkey());
        if (HotkeyBinding.HasDuplicates([
            settings.ConvertWordHotkey,
            settings.ConvertSelectionHotkey,
            settings.UndoHotkey,
            settings.PauseHotkey,
            settings.ConvertLineHotkey,
        ]))
        {
            settings.ConvertWordHotkey = AppSettings.DefaultConvertWordHotkey();
            settings.ConvertSelectionHotkey = AppSettings.DefaultConvertSelectionHotkey();
            settings.UndoHotkey = AppSettings.DefaultUndoHotkey();
            settings.PauseHotkey = AppSettings.DefaultPauseHotkey();
            settings.ConvertLineHotkey = AppSettings.DefaultConvertLineHotkey();
        }

        if (!Enum.IsDefined(settings.CorrectionProfile))
        {
            settings.CorrectionProfile = CorrectionProfile.Balanced;
        }
        settings.ExcludedProcesses ??= new AppSettings().ExcludedProcesses;
        settings.CustomRussianWords ??= [];
        settings.CustomEnglishWords ??= [];
        settings.CustomNeverCorrectWords ??= [];
        settings.CustomAutoReplacements ??= [];
        settings.ApplicationLayoutRules ??= [];
        settings.Snippets ??= [];

        if (settings.LastUpdateCheckUtc?.ToUniversalTime() > DateTime.UtcNow)
        {
            settings.LastUpdateCheckUtc = null;
        }
        settings.LastUpdateCheckMessage = NormalizeSingleLine(settings.LastUpdateCheckMessage);
        settings.LastAvailableUpdateTagName = NormalizeSingleLine(settings.LastAvailableUpdateTagName);
        settings.LastAvailableUpdatePageUrl = NormalizeSingleLine(settings.LastAvailableUpdatePageUrl);
        if (!IsStoredUpdateNewer(settings.LastAvailableUpdateTagName))
        {
            settings.LastAvailableUpdateTagName = "";
            settings.LastAvailableUpdatePageUrl = "";
        }

        settings.ExcludedProcesses = NormalizeList(settings.ExcludedProcesses
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(NormalizeProcessName));
        settings.CustomRussianWords = NormalizeList(settings.CustomRussianWords);
        settings.CustomEnglishWords = NormalizeList(settings.CustomEnglishWords);
        settings.CustomNeverCorrectWords = NormalizeList(settings.CustomNeverCorrectWords);
        settings.CustomAutoReplacements = AutoReplacementRule.Normalize(settings.CustomAutoReplacements);
        settings.ApplicationLayoutRules = ApplicationLayoutRule.Parse(settings.ApplicationLayoutRules
            .Where(rule => rule is not null && !string.IsNullOrWhiteSpace(rule.ProcessName))
            .Select(rule => rule.ToString()));
        settings.Snippets = settings.Snippets
            .Where(rule => rule is not null && SnippetRule.IsValidTrigger(rule.Trigger) && SnippetRule.IsValidReplacement(rule.Replacement))
            .GroupBy(rule => rule.Trigger.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(group => group.Last() with { Trigger = group.Key })
            .OrderBy(rule => rule.Trigger, StringComparer.OrdinalIgnoreCase)
            .ToList();
        settings.ConvertRecentWordCount = Math.Clamp(settings.ConvertRecentWordCount, 1, 20);
        if (settings.BuiltInReplacementsVersion < AutoReplacementDefaults.Version)
        {
            AutoReplacementDefaults.MergeInto(settings.CustomAutoReplacements);
            settings.CustomAutoReplacements = AutoReplacementRule.Normalize(settings.CustomAutoReplacements);
            settings.BuiltInReplacementsVersion = AutoReplacementDefaults.Version;
        }

        return settings;
    }

    internal static string NormalizeProcessName(string value)
    {
        var name = Path.GetFileName(value.Trim());
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }

    private static string NormalizeSound(string? value, string fallback)
    {
        return SoundPlayerNames.All.Contains(value) ? value! : fallback;
    }

    private static List<string> NormalizeList(IEnumerable<string> values)
    {
        return values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string NormalizeSingleLine(string? value)
    {
        return (value ?? "").ReplaceLineEndings(" ").Trim();
    }

    private static bool IsStoredUpdateNewer(string tagName)
    {
        if (string.IsNullOrWhiteSpace(tagName))
        {
            return false;
        }

        return Version.TryParse(tagName.Trim().TrimStart('v', 'V'), out var version)
            && version > ApplicationInfo.CurrentVersion;
    }
}
