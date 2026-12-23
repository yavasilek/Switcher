using System.Diagnostics;

namespace Switcher;

internal sealed record LastTypedSegment(string Word, string Delimiter);

internal enum CaretWordSelection
{
    Previous,
    Next,
}

internal sealed record LastCorrection(
    string OriginalText,
    string CorrectedText,
    KeyboardLayout SourceLayout,
    KeyboardLayout TargetLayout);

internal readonly record struct ForegroundFocusKey(IntPtr ForegroundWindow, IntPtr FocusedControl)
{
    public bool Matches(ForegroundFocusKey current) =>
        ForegroundWindow != IntPtr.Zero && FocusedControl != IntPtr.Zero && this == current;
}

internal sealed record PasswordFieldDetection(bool IsPassword, string Source, string Detail, DateTime CheckedAt)
{
    public bool LatinPreferred { get; init; }
    public static PasswordFieldDetection NotChecked { get; } = new(false, "нет", "ещё не проверялось", DateTime.MinValue);

    public string ToDiagnosticText()
    {
        if (CheckedAt == DateTime.MinValue)
        {
            return Detail;
        }

        var status = IsPassword ? "да" : "нет";
        return $"{status}; {Source}: {Detail}; {CheckedAt:HH:mm:ss}";
    }
}

internal sealed class DiagnosticState
{
    public DateTime StartedAtUtc { get; } = DateTime.UtcNow;
    public DateTime? LastHookEventUtc { get; set; }
    public DateTime? LastHookReinstallUtc { get; set; }
    public int HookReinstallCount { get; set; }
    public string CurrentWord { get; set; } = "";
    public string LastWord { get; set; } = "";
    public string LastKey { get; set; } = "";
    public string LastDecision { get; set; } = "ожидание ввода";
    public string LastFailure { get; set; } = "нет";
    public string LastLayoutSwitch { get; set; } = "нет";
    public string LastInputMethod { get; set; } = "нет";
    public PasswordFieldDetection LastPasswordDetection { get; set; } = PasswordFieldDetection.NotChecked;
}

internal sealed record CorrectionResult(
    string Text,
    LayoutDirection Direction,
    KeyboardLayout SourceLayout,
    KeyboardLayout TargetLayout);

internal enum LayoutDirection
{
    LatinToCyrillic,
    CyrillicToLatin,
}

internal enum KeyboardLayout
{
    English,
    Russian,
}

internal enum DetectedKeyboardLayout
{
    English,
    Russian,
    Other,
    Unknown,
}

internal enum CorrectionProfile
{
    Careful,
    Balanced,
    Bold,
}

internal sealed record LayoutSwitchResult(
    KeyboardLayout Target,
    string Before,
    string After,
    bool Success,
    int Attempts)
{
    public override string ToString()
    {
        return $"{Before} -> {After}, цель {Target}, попыток {Attempts}, {(Success ? "успех" : "не подтверждено")}";
    }
}

internal sealed record ForegroundWindowInfo(
    string ProcessName,
    string ProcessPath,
    string Title,
    string LayoutName);

internal sealed record ProcessOption(string ProcessName, string Title)
{
    public bool HasWindow => !string.IsNullOrWhiteSpace(Title);

    public string DisplayText => HasWindow
        ? $"{ProcessName} - {Title}"
        : ProcessName;

    public static ProcessOption? TryCreate(Process process)
    {
        try
        {
            var processName = process.ProcessName;
            if (string.IsNullOrWhiteSpace(processName))
            {
                return null;
            }

            return new ProcessOption(processName, process.MainWindowTitle ?? "");
        }
        catch
        {
            return null;
        }
        finally
        {
            process.Dispose();
        }
    }

    public override string ToString()
    {
        return DisplayText;
    }
}
