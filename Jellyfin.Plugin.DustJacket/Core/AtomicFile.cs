namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Writes a file so that a stop half-way leaves the old one: to a temporary file first, which then replaces it.</summary>
public static class AtomicFile
{
    public static void WriteText(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path + ".tmp", text);
        File.Move(path + ".tmp", path, true);
    }
}
