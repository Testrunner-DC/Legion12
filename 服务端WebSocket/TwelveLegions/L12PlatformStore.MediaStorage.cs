namespace TwelveLegions.Server;

// Advisory only. A file can also be used by older releases or a recovery point.
// The admin response contains aggregate counts only, never a path or a removal list.
internal sealed record MediaStorageReview(int Records, int UnreferencedActive, int ReferencedDeleted,
    int KnownFiles, int MissingFiles, int UnlistedFiles, long UnlistedBytes, int SharedVariants,
    int SkippedEntries, bool RemovalAuthorized = false);

public sealed partial class L12PlatformStore
{
    internal MediaStorageReview ReviewMediaStorage()
    {
        HashSet<string> files = new(StringComparer.Ordinal);
        int total, unused, deleted, variants = 0;
        lock (_gate)
        {
            var rows = _data.SiteMedia.ToArray();
            var views = CreateSiteMediaViews(rows);
            total = rows.Length;
            unused = deleted = 0;
            for (var i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                if (row.DeletedAt is null && views[i].ReferenceCount == 0) unused++;
                if (row.DeletedAt is not null && views[i].ReferenceCount > 0) deleted++;
                foreach (var name in new[] { row.OriginalFile, row.DesktopFile, row.MobileFile, row.ThumbnailFile })
                {
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    variants++;
                    files.Add(name);
                }
            }
        }

        var known = files.Count;
        var root = new DirectoryInfo(SiteMediaRoot);
        int skipped = 0, unlisted = 0;
        long bytes = 0;
        if (root.Exists)
        {
            if (root.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Unsupported media root");
            foreach (var item in root.EnumerateFileSystemInfos())
            {
                if (item is not FileInfo file || file.Attributes.HasFlag(FileAttributes.ReparsePoint)
                    || file.Name.StartsWith('.') || file.Name.EndsWith(".upload", StringComparison.OrdinalIgnoreCase))
                {
                    skipped++;
                    continue;
                }
                if (files.Remove(file.Name)) continue;
                unlisted++;
                bytes = checked(bytes + file.Length);
            }
        }
        return new(total, unused, deleted, known, files.Count, unlisted, bytes, variants - known, skipped);
    }
}
