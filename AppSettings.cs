using System.Text.Json.Serialization;

namespace Switcher;

internal sealed record AppSettings
{
    public static HotkeyBinding DefaultConvertWordHotkey() => HotkeyBinding.CtrlAlt(Keys.Space);
    public static HotkeyBinding DefaultConvertSelectionHotkey() => HotkeyBinding.CtrlAlt(Keys.Enter);
    public static HotkeyBinding DefaultUndoHotkey() => HotkeyBinding.CtrlAlt(Keys.Back);
    public static HotkeyBinding DefaultPauseHotkey() => HotkeyBinding.CtrlAlt(Keys.P);
    public static HotkeyBinding DefaultConvertLineHotkey() => HotkeyBinding.CtrlAlt(Keys.L);

    public bool AutoSwitch { get; set; } = true;
    public bool Paused { get; set; }
    public bool Sound { get; set; } = true;
    public bool StartWithWindows { get; set; }
    public bool AutoCheckUpdates { get; set; } = true;
    public bool LearnFromManualCorrections { get; set; } = true;
    public bool AggressiveShortWords { get; set; }
    public bool ClipboardFallback { get; set; } = true;
    public bool AutoHealKeyboardHook { get; set; } = true;
    public bool IgnorePasswordFields { get; set; } = true;
    public bool EscapeUndo { get; set; } = true;
    public bool CapsLockSwitch { get; set; }
    public bool EnableSnippets { get; set; } = true;
    public bool EnableWindowLayoutMemory { get; set; } = true;
    public bool EnableApplicationLayoutRules { get; set; } = true;
    public bool ForceLatinInWebFields { get; set; } = true;
    public bool DarkTheme { get; set; }
    public bool FirstRunHintShown { get; set; }
    public CorrectionProfile CorrectionProfile { get; set; } = CorrectionProfile.Balanced;
    public int BuiltInReplacementsVersion { get; set; }
    public DateTime? LastUpdateCheckUtc { get; set; }
    public bool LastUpdateCheckFailed { get; set; }
    public string LastUpdateCheckMessage { get; set; } = "";
    public string LastAvailableUpdateTagName { get; set; } = "";
    public string LastAvailableUpdatePageUrl { get; set; } = "";
    public string EnToRuSound { get; set; } = SoundPlayerNames.Asterisk;
    public string RuToEnSound { get; set; } = SoundPlayerNames.Question;
    public HotkeyBinding ConvertWordHotkey { get; set; } = DefaultConvertWordHotkey();
    public HotkeyBinding ConvertSelectionHotkey { get; set; } = DefaultConvertSelectionHotkey();
    public HotkeyBinding UndoHotkey { get; set; } = DefaultUndoHotkey();
    public HotkeyBinding PauseHotkey { get; set; } = DefaultPauseHotkey();
    public HotkeyBinding ConvertLineHotkey { get; set; } = DefaultConvertLineHotkey();
    public int ConvertRecentWordCount { get; set; } = 8;
    public List<string> ExcludedProcesses { get; set; } =
    [
        "1password",
        "bitwarden",
        "keepass",
        "keepassxc",
        "lastpass",
        "cmd",
        "powershell",
        "pwsh",
        "wt",
        "windowsterminal",
    ];

    public List<string> CustomRussianWords { get; set; } = [];
    public List<string> CustomEnglishWords { get; set; } = [];
    public List<string> CustomNeverCorrectWords { get; set; } = [];
    public List<AutoReplacementRule> CustomAutoReplacements { get; set; } = [];
    public List<ApplicationLayoutRule> ApplicationLayoutRules { get; set; } = [];
    public List<SnippetRule> Snippets { get; set; } = [];
    // These lists contain user input. Keep them in memory only.
    [JsonIgnore]
    public List<CorrectionHistoryItem> History { get; set; } = [];
    [JsonIgnore]
    public List<DecisionLogItem> DecisionLog { get; set; } = [];
}
