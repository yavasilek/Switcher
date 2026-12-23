using System.Text;
using System.Text.Json;

namespace Switcher;

internal static class Program
{
    private const string MutexName = "Local\\Switcher.RuEn.AutoLayout";

    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length > 0)
        {
            if (args.Contains("--self-test", StringComparer.OrdinalIgnoreCase))
            {
                Environment.ExitCode = SelfTest.Run();
                return;
            }

            if (args.Contains("--install-startup", StringComparer.OrdinalIgnoreCase))
            {
                StartupManager.SetEnabled(true, Application.ExecutablePath);
                return;
            }

            if (args.Contains("--uninstall-startup", StringComparer.OrdinalIgnoreCase))
            {
                StartupManager.SetEnabled(false);
                return;
            }

            if (args.Contains("--install", StringComparer.OrdinalIgnoreCase))
            {
                InstallManager.InstallCurrentExecutable();
                return;
            }

            if (args.Contains("--uninstall", StringComparer.OrdinalIgnoreCase))
            {
                InstallManager.RemoveInstalledCopy();
                return;
            }
        }

        using var mutex = new Mutex(true, MutexName, out var createdNew);
        if (!createdNew)
        {
            return;
        }

        ApplicationConfiguration.Initialize();
        if (!args.Contains("--portable", StringComparer.OrdinalIgnoreCase)
            && !args.Contains("--updated", StringComparer.OrdinalIgnoreCase)
            && InstallManager.ShouldPromptForPortableLaunch)
        {
            var choice = MessageBox.Show(
                "Switcher запущен как portable-версия.\r\n\r\nДа - установить в систему и запустить установленную копию.\r\nНет - продолжить portable-запуск.\r\nОтмена - закрыть.",
                "Switcher",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Question);

            if (choice == DialogResult.Cancel)
            {
                return;
            }

            if (choice == DialogResult.Yes)
            {
                var installedPath = InstallManager.InstallCurrentExecutable();
                InstallManager.ScheduleStartAfterExit(installedPath, Environment.ProcessId);
                return;
            }
        }

        try
        {
            using var context = new SwitcherApplicationContext(args.Contains("--show-settings", StringComparer.OrdinalIgnoreCase));
            Application.Run(context);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or DecoderFallbackException or InvalidDataException)
        {
            MessageBox.Show($"Не удалось запустить Switcher. Проверьте файл %APPDATA%\\Switcher\\settings.json.\r\n{ex.Message}",
                "Switcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Environment.ExitCode = 1;
        }
    }
}
