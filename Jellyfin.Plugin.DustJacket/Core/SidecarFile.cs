namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Reads a metadata file next to a book. Anything unusual (missing, a folder, too big, unreadable) gives null.</summary>
public static class SidecarFile
{
    /// <summary>Files larger than this are ignored: a real metadata file is a few kilobytes, even with many chapters.</summary>
    public const int MaxBytes = 2 * 1024 * 1024;

    public static string? Read(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists && info.Length <= MaxBytes ? File.ReadAllText(path) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
