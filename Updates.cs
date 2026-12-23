using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace Switcher;

internal static class ApplicationInfo
{
    public const string Repository = "yavasilek/Switcher";
    public const string LatestReleaseApiUrl = $"https://api.github.com/repos/{Repository}/releases/latest";
    public const string ReleasesUrl = $"https://github.com/{Repository}/releases";

    public static Version CurrentVersion { get; } = GetCurrentVersion();

    public static string CurrentVersionText => CurrentVersion.ToString(3);

    private static Version GetCurrentVersion()
    {
        var informational = typeof(Program).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion
            .Split('+', 2)[0];

        if (Version.TryParse(informational, out var version))
        {
            return version;
        }

        return typeof(Program).Assembly.GetName().Version ?? new Version(0, 0, 0);
    }
}

internal static class InstallManager
{
    private const string AppFolderName = "Switcher";
    private const string ExeName = "Switcher.exe";

    public static string InstallDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs",
        AppFolderName);

    public static string InstalledExePath => Path.Combine(InstallDirectory, ExeName);

    public static string PreferredStartupPath => IsInstalled ? InstalledExePath : Application.ExecutablePath;

    public static bool IsCurrentInstanceInstalled => SamePath(Application.ExecutablePath, InstalledExePath);

    public static bool IsInstalled => File.Exists(InstalledExePath);

    public static bool ShouldPromptForPortableLaunch => !IsCurrentInstanceInstalled;

    public static string InstallCurrentExecutable()
    {
        Directory.CreateDirectory(InstallDirectory);
        EnsureInstallDirectory();
        if (!IsCurrentInstanceInstalled)
        {
            var staged = Path.Combine(InstallDirectory, $"Switcher.{Guid.NewGuid():N}.tmp");
            try
            {
                File.Copy(Application.ExecutablePath, staged);
                File.Move(staged, InstalledExePath, overwrite: true);
            }
            finally
            {
                DeleteStagedFile(staged);
            }
        }

        CreateStartMenuShortcut(InstalledExePath);
        StartupManager.SetEnabled(true, InstalledExePath);
        return InstalledExePath;
    }

    public static void RemoveInstalledCopy()
    {
        if (Directory.Exists(InstallDirectory))
        {
            EnsureInstallDirectory();
            if (IsCurrentInstanceInstalled)
            {
                RunAfterExit("uninstall", InstalledExePath, Environment.ProcessId);
            }
            else
            {
                File.Delete(InstalledExePath);
                if (!Directory.EnumerateFileSystemEntries(InstallDirectory).Any())
                {
                    Directory.Delete(InstallDirectory);
                }
            }
        }

        if (StartupManager.IsEnabledForPath(InstalledExePath))
        {
            StartupManager.SetEnabled(false);
        }

        File.Delete(GetStartMenuShortcutPath());
    }

    private static void EnsureInstallDirectory()
    {
        if ((File.GetAttributes(InstallDirectory) & FileAttributes.ReparsePoint) != 0)
        {
            throw new IOException("Каталог установки Switcher является ссылкой.");
        }
    }

    internal static void DeleteStagedFile(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public static void ScheduleReplacement(VerifiedUpdate update, string targetExe, int processId)
    {
        try
        {
            RunAfterExit("replace", targetExe, processId, update);
        }
        catch
        {
            DeleteStagedFile(update.Path);
            throw;
        }
    }

    public static void ScheduleStartAfterExit(string executablePath, int processId)
    {
        RunAfterExit("start", executablePath, processId);
    }

    private static void RunAfterExit(string action, string target, int processId, VerifiedUpdate? update = null)
    {
        // No batch file: paths with Cyrillic characters, '%', '&' or quotes remain data.
        var start = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            ArgumentList = { "-NoProfile", "-NonInteractive", "-Command", AfterExitScript },
            CreateNoWindow = true,
            UseShellExecute = false,
            WorkingDirectory = Environment.SystemDirectory,
        };
        start.Environment["SWITCHER_ACTION"] = action;
        start.Environment["SWITCHER_PID"] = processId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        start.Environment["SWITCHER_TARGET"] = target;
        start.Environment["SWITCHER_SOURCE"] = update?.Path;
        start.Environment["SWITCHER_SHA256"] = update?.Sha256;
        using var helper = Process.Start(start) ?? throw new IOException("Не удалось запустить помощник Switcher.");
    }

    // Only run the staged program after checking the installed bytes again. Keep the
    // original executable on the same volume until the new process has started.
    private const string AfterExitScript = """
        $ErrorActionPreference = 'Stop'
        $action = $env:SWITCHER_ACTION
        $target = $env:SWITCHER_TARGET
        $source = $env:SWITCHER_SOURCE
        $hash = $env:SWITCHER_SHA256
        $parentId = [int]$env:SWITCHER_PID
        $env:SWITCHER_ACTION = $env:SWITCHER_PID = $env:SWITCHER_TARGET = $env:SWITCHER_SOURCE = $env:SWITCHER_SHA256 = $null

        function Start-Switcher {
            $info = [Diagnostics.ProcessStartInfo]::new($target, '--updated')
            $info.UseShellExecute = $false
            $info.CreateNoWindow = $true
            $info.WorkingDirectory = [IO.Path]::GetDirectoryName($target)
            [Diagnostics.Process]::Start($info).Dispose()
        }

        try {
            $parent = $null
            try { $parent = [Diagnostics.Process]::GetProcessById($parentId) } catch [ArgumentException] {}
            if ($parent -and -not $parent.WaitForExit(60000)) { exit 1 }
            if ($action -eq 'start') { Start-Switcher; exit }
            if ($action -eq 'uninstall') {
                $dir = [IO.Path]::GetDirectoryName($target)
                if ([IO.File]::GetAttributes($dir) -band [IO.FileAttributes]::ReparsePoint) { exit 1 }
                [IO.File]::Delete($target)
                try { [IO.Directory]::Delete($dir) } catch [IO.IOException] {}
                exit
            }
            if ($action -ne 'replace') { exit 1 }

            $backup = $source + '.bak'
            $replaced = $false
            try {
                [IO.File]::Replace($source, $target, $backup)
                $replaced = $true
                $stream = [IO.File]::OpenRead($target)
                try {
                    $sha = [Security.Cryptography.SHA256]::Create()
                    $actual = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '')
                    if ($actual -ne $hash) { throw 'SHA-256 mismatch' }
                    Start-Switcher
                } finally { $stream.Dispose() }
            } catch {
                if ($replaced) { [IO.File]::Replace($backup, $target, $source) }
                if ([IO.File]::Exists($target)) { Start-Switcher }
                exit 1
            }
            [IO.File]::Delete($backup)
        } finally {
            if ($action -eq 'replace') { [IO.File]::Delete($source) }
        }
        """;

    private static void CreateStartMenuShortcut(string installedExe)
    {
        var shortcutPath = GetStartMenuShortcutPath();
        Directory.CreateDirectory(Path.GetDirectoryName(shortcutPath)!);
        var shellType = Type.GetTypeFromProgID("WScript.Shell", throwOnError: true)!;
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic shortcut = shell.CreateShortcut(shortcutPath);
        shortcut.TargetPath = installedExe;
        shortcut.WorkingDirectory = InstallDirectory;
        shortcut.Arguments = "";
        shortcut.Description = "Switcher";
        shortcut.Save();
    }

    private static string GetStartMenuShortcutPath()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            "Programs",
            "Switcher.lnk");
    }

    private static bool SamePath(string left, string right)
    {
        return string.Equals(
            Path.GetFullPath(left).TrimEnd(Path.DirectorySeparatorChar),
            Path.GetFullPath(right).TrimEnd(Path.DirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase);
    }
}

internal sealed record UpdateInfo(string TagName, Version Version, long Size, string? Sha256)
{
    public bool IsNewer => Version > ApplicationInfo.CurrentVersion;
    public string PageUrl => $"{ApplicationInfo.ReleasesUrl}/tag/{TagName}";
    public string DownloadUrl => $"{ApplicationInfo.ReleasesUrl}/download/{TagName}/Switcher.exe";
}

internal sealed record VerifiedUpdate(string Path, string Sha256);

internal sealed record DownloadProgress(long BytesReceived, long? TotalBytes)
{
    public int? Percent => TotalBytes is > 0
        ? (int)Math.Clamp(BytesReceived * 100 / TotalBytes.Value, 0, 100)
        : null;

    public string StatusText
    {
        get
        {
            var received = FormatBytes(BytesReceived);
            return TotalBytes is > 0
                ? $"{Percent ?? 0}% ({received} из {FormatBytes(TotalBytes.Value)})"
                : received;
        }
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB"];
        var value = (double)Math.Max(0, bytes);
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0
            ? $"{value:0} {units[unit]}"
            : $"{value:0.0} {units[unit]}";
    }
}

internal static class UpdateManager
{
    private const long MaxUpdateBytes = 256 * 1024 * 1024;
    private static readonly HttpClient Client = CreateClient();

    public static async Task<UpdateInfo> CheckLatestAsync(CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(6));
        using var response = await GetAsync(ApplicationInfo.LatestReleaseApiUrl, timeout.Token).ConfigureAwait(false);
        await response.Content.LoadIntoBufferAsync(1024 * 1024, timeout.Token).ConfigureAwait(false);
        using var document = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(timeout.Token).ConfigureAwait(false));
        return ParseRelease(document.RootElement);
    }

    internal static UpdateInfo ParseRelease(JsonElement release)
    {
        var tag = release.GetProperty("tag_name").GetString();
        if (string.IsNullOrEmpty(tag)
            || tag[0] is not ('v' or 'V')
            || !Version.TryParse(tag.AsSpan(1), out var version)
            || version.Build < 0 || !tag.AsSpan(1).SequenceEqual(version.ToString())
            || (release.TryGetProperty("draft", out var draft) && draft.GetBoolean())
            || (release.TryGetProperty("prerelease", out var pre) && pre.GetBoolean()))
        {
            throw new InvalidDataException("Некорректная версия релиза Switcher.");
        }

        var assets = release.GetProperty("assets").EnumerateArray();
        var file = assets.FirstOrDefault(asset => asset.GetProperty("name").GetString() == "Switcher.exe");
        if (file.ValueKind == JsonValueKind.Undefined
            || !file.TryGetProperty("size", out var size) || !size.TryGetInt64(out var bytes)
            || bytes is <= 0 or > MaxUpdateBytes)
        {
            throw new InvalidDataException("В релизе нет Switcher.exe допустимого размера.");
        }

        // Build asset URLs from the known repository and a canonical version tag.
        // Older GitHub releases can lack a digest but include our checksum file.
        var digest = file.TryGetProperty("digest", out var value) ? value.GetString() : null;
        if (digest is not null)
        {
            if (!digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) || !IsSha256(digest[7..]))
            {
                throw new InvalidDataException("Некорректная контрольная сумма релиза.");
            }
            digest = digest[7..];
        }
        else if (!assets.Any(asset => asset.GetProperty("name").GetString() == "Switcher.exe.sha256"))
        {
            throw new InvalidDataException("В релизе нет контрольной суммы SHA-256.");
        }

        return new UpdateInfo(tag, version, bytes, digest);
    }

    internal static string ParseChecksum(string text)
    {
        var fields = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length != 2 || fields[1] != "Switcher.exe" || !IsSha256(fields[0]))
        {
            throw new InvalidDataException("Некорректный файл Switcher.exe.sha256.");
        }
        return fields[0];
    }

    private static bool IsSha256(string text) => text.Length == 64 && text.All(char.IsAsciiHexDigit);

    public static async Task<VerifiedUpdate> DownloadUpdateAsync(
        UpdateInfo update,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!update.IsNewer)
        {
            throw new InvalidOperationException("Недоступно обновление на текущую или более старую версию.");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(10));
        var token = timeout.Token;
        var hash = update.Sha256;
        if (hash is null)
        {
            using var checksum = await GetAsync(update.DownloadUrl + ".sha256", token).ConfigureAwait(false);
            await checksum.Content.LoadIntoBufferAsync(512, token).ConfigureAwait(false);
            hash = ParseChecksum(await checksum.Content.ReadAsStringAsync(token).ConfigureAwait(false));
        }

        using var response = await GetAsync(update.DownloadUrl, token).ConfigureAwait(false);
        if (response.Content.Headers.ContentLength is long size && size != update.Size)
        {
            throw new InvalidDataException("Размер обновления не совпадает с размером в релизе.");
        }

        await using var source = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        // File.Replace needs both files on the same volume, including for portable installs.
        var directory = Path.GetDirectoryName(Application.ExecutablePath)!;
        var stage = Path.Combine(directory, $"Switcher.{Guid.NewGuid():N}.exe");
        var target = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
        try
        {
            await using (target)
            {
                await CopyVerifiedAsync(source, target, update.Size, hash, progress, token).ConfigureAwait(false);
            }

            return new VerifiedUpdate(stage, hash);
        }
        catch
        {
            InstallManager.DeleteStagedFile(stage);
            throw;
        }
    }

    internal static async Task CopyVerifiedAsync(Stream source, Stream target, long size, string expectedHash,
        IProgress<DownloadProgress>? progress, CancellationToken token)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[81920];
        long received = 0;
        int percent = 0;
        progress?.Report(new DownloadProgress(0, size));
        while (true)
        {
            var read = await source.ReadAsync(buffer, token).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }
            received += read;
            if (received > size)
            {
                throw new InvalidDataException("Превышен ожидаемый размер обновления.");
            }
            hash.AppendData(buffer, 0, read);
            await target.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
            var next = (int)(received * 100 / size);
            if (next > percent && next < 100)
            {
                percent = next;
                progress?.Report(new DownloadProgress(received, size));
            }
        }

        if (received != size || !Convert.ToHexString(hash.GetHashAndReset()).Equals(expectedHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Обновление повреждено. Проверка размера и SHA-256 не пройдена.");
        }
        progress?.Report(new DownloadProgress(received, size));
    }

    private static async Task<HttpResponseMessage> GetAsync(string url, CancellationToken token)
    {
        var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        try
        {
            return response.EnsureSuccessStatusCode();
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"Switcher/{ApplicationInfo.CurrentVersionText}");
        return client;
    }
}
