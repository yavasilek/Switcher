using System.Drawing.Drawing2D;
using System.Media;
using Microsoft.Win32;

namespace Switcher;

internal static class SoundPlayerNames
{
    public const string None = "Без звука";
    public const string Asterisk = "Asterisk";
    public const string Question = "Question";
    public const string Beep = "Beep";
    public const string Exclamation = "Exclamation";
    public const string Hand = "Hand";

    public static readonly string[] All = [Asterisk, Question, Beep, Exclamation, Hand, None];

    public static void Play(string name)
    {
        switch (name)
        {
            case Asterisk:
                SystemSounds.Asterisk.Play();
                break;
            case Question:
                SystemSounds.Question.Play();
                break;
            case Beep:
                SystemSounds.Beep.Play();
                break;
            case Exclamation:
                SystemSounds.Exclamation.Play();
                break;
            case Hand:
                SystemSounds.Hand.Play();
                break;
        }
    }
}

internal static class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Switcher";

    public static bool IsEnabledForPath(string executablePath)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
        return key?.GetValue(ValueName) is string value
            && string.Equals(value.Trim().Trim('"'), executablePath, StringComparison.OrdinalIgnoreCase);
    }

    public static void SetEnabled(bool enabled, string? executablePath = null)
    {
        using var key = enabled ? Registry.CurrentUser.CreateSubKey(RunKey) : Registry.CurrentUser.OpenSubKey(RunKey, true);
        if (key is null)
        {
            return;
        }

        if (enabled)
        {
            key.SetValue(ValueName, $"\"{executablePath ?? Application.ExecutablePath}\"");
        }
        else
        {
            key.DeleteValue(ValueName, false);
        }
    }
}

internal static class TrayIconFactory
{
    public static Icon Create() => Create(null, false);

    public static Icon Create(KeyboardLayout? layout, bool paused)
    {
        var bitmap = new Bitmap(32, 32);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var background = new LinearGradientBrush(
            new Rectangle(0, 0, 32, 32),
            Color.FromArgb(24, 32, 43),
            paused ? Color.FromArgb(107, 114, 128) : layout == KeyboardLayout.Russian ? Color.FromArgb(37, 99, 235) : Color.FromArgb(15, 118, 110),
            LinearGradientMode.ForwardDiagonal);
        graphics.FillEllipse(background, 1, 1, 30, 30);
        if (layout is not null)
        {
            using var font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Pixel);
            using var brush = new SolidBrush(Color.White);
            var label = paused ? "||" : layout == KeyboardLayout.Russian ? "RU" : "EN";
            var size = graphics.MeasureString(label, font);
            graphics.DrawString(label, font, brush, (32 - size.Width) / 2F, (32 - size.Height) / 2F);
        }
        else
        {
        using var pen = new Pen(Color.FromArgb(226, 232, 240), 2.2F);
        graphics.DrawLine(pen, 9, 12, 21, 12);
        graphics.DrawLine(pen, 21, 12, 17, 8);
        graphics.DrawLine(pen, 21, 12, 17, 16);
        graphics.DrawLine(pen, 23, 20, 11, 20);
        graphics.DrawLine(pen, 11, 20, 15, 16);
        graphics.DrawLine(pen, 11, 20, 15, 24);
        }
        var handle = bitmap.GetHicon();
        try
        {
            return (Icon)Icon.FromHandle(handle).Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(handle);
            bitmap.Dispose();
        }
    }
}
