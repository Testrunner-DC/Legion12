using System.Text.Json;

namespace TwelveLegions.Server;

// A separate operator-owned collector publishes sizes only. Never read a directory
// selected by the document, or attribute its count to an overridden path.
internal sealed record L12StorageCounters(int Schema, long Observed, long? OptReleases,
    long? WwwReleases, long? OptBackups, long? WwwBackups)
{
    internal static string ReleaseRoot(string basePath) =>
        basePath.StartsWith("/opt/legion12-releases/", StringComparison.Ordinal)
            ? "/opt/legion12-releases" : "/www/legion12/releases";

    internal L12StorageCategorySample? Measure(string path, DateTimeOffset now)
    {
        var seconds = now.ToUnixTimeSeconds();
        if (Schema != 1 || Observed > seconds || Observed < seconds - 900) return null;
        var bytes = path switch
        {
            "/opt/legion12-releases" => OptReleases,
            "/www/legion12/releases" => WwwReleases,
            "/opt/legion12-deployment/runtime-backups" => OptBackups,
            "/www/legion12/runtime-backups" => WwwBackups,
            _ => null
        };
        return bytes is >= 0 ? new(bytes.Value, L12StorageCategoryState.Ok) : null;
    }

    internal static L12StorageCounters? Read()
    {
        const string folder = "/run/legion12-storage";
        const string path = folder + "/sizes.json";
        try
        {
            if (!Directory.Exists(folder) || new DirectoryInfo(folder).LinkTarget is not null
                || new FileInfo(path) is not { Exists: true, Length: > 0 and <= 1024, LinkTarget: null })
                return null;
            if (OperatingSystem.IsLinux())
            {
                const UnixFileMode writable = UnixFileMode.GroupWrite | UnixFileMode.OtherWrite;
                if (((File.GetUnixFileMode(folder) | File.GetUnixFileMode(path)) & writable) != 0) return null;
            }
            return JsonSerializer.Deserialize<L12StorageCounters>(File.ReadAllBytes(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }
}
