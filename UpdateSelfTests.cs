using System.Security.Cryptography;
using System.Text.Json;

namespace Switcher;

internal static class UpdateSelfTests
{
    public static void Run(List<string> failures)
    {
        try
        {
            var bytes = "example"u8.ToArray();
            var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            var metadata = $$"""
                {
                    "tag_name":"v1.2.3",
                    "assets":[
                        {"name":"Switcher.exe","size":7,"digest":"sha256:{{hash}}"},
                        {"name":"Switcher.exe.sha256","size":80}
                    ]
                }
                """;

            static UpdateInfo Read(string json)
            {
                using var document = JsonDocument.Parse(json);
                return UpdateManager.ParseRelease(document.RootElement);
            }

            var update = Read(metadata);
            var old = Read(metadata.Replace($"\"sha256:{hash}\"", "null"));
            if (update.DownloadUrl != "https://github.com/yavasilek/Switcher/releases/download/v1.2.3/Switcher.exe"
                || update.Sha256 != hash || update.Size != bytes.Length || old.Sha256 is not null
                || UpdateManager.ParseChecksum(hash + "  Switcher.exe\r\n") != hash)
            {
                failures.Add("UPDATE: metadata or legacy checksum mismatch.");
            }

            void MustReject(string name, Action operation)
            {
                try
                {
                    operation();
                    failures.Add($"UPDATE: accepted {name}.");
                }
                catch (InvalidDataException) { }
            }

            MustReject("invalid version", () => Read(metadata.Replace("v1.2.3", "v1.2.3/other")));
            MustReject("oversized asset", () => Read(metadata.Replace(":7,", ":999999999,")));
            MustReject("invalid digest", () => Read(metadata.Replace(hash, "invalid")));
            MustReject("missing digest", () => Read(metadata.Replace($"\"sha256:{hash}\"", "null")
                .Replace("Switcher.exe.sha256", "other")));
            MustReject("wrong filename", () => UpdateManager.ParseChecksum(hash + "  other.exe"));

            void Copy(long size, string digest)
            {
                using var source = new MemoryStream(bytes);
                using var target = new MemoryStream();
                UpdateManager.CopyVerifiedAsync(source, target, size, digest, null, CancellationToken.None)
                    .GetAwaiter().GetResult();
                if (!target.ToArray().AsSpan().SequenceEqual(bytes))
                {
                    failures.Add("UPDATE: contents changed.");
                }
            }

            Copy(bytes.Length, hash);
            MustReject("short download", () => Copy(bytes.Length + 1, hash));
            MustReject("long download", () => Copy(bytes.Length - 1, hash));
            MustReject("corrupt download", () => Copy(bytes.Length, new string('0', 64)));
        }
        catch (Exception ex)
        {
            failures.Add($"UPDATE: {ex.Message}");
        }
    }
}
