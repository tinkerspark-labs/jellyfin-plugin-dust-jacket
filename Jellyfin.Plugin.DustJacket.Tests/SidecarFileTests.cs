using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public sealed class SidecarFileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("sidecar-test-").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    private string Make(string name, string content)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public void An_existing_file_is_read()
    {
        Assert.Equal("{\"title\":\"T\"}", SidecarFile.Read(Make("metadata.json", "{\"title\":\"T\"}")));
    }

    [Fact]
    public void A_missing_file_gives_nothing()
    {
        Assert.Null(SidecarFile.Read(Path.Combine(_folder, "metadata.json")));
    }

    [Fact]
    public void A_folder_with_that_name_gives_nothing()
    {
        var path = Path.Combine(_folder, "metadata.json");
        Directory.CreateDirectory(path);

        Assert.Null(SidecarFile.Read(path));
    }

    [Fact]
    public void A_file_over_the_size_limit_is_not_read()
    {
        Assert.Null(SidecarFile.Read(Make("metadata.json", new string('x', SidecarFile.MaxBytes + 1))));
    }

    [Fact]
    public void A_file_locked_by_someone_else_gives_nothing()
    {
        var path = Make("metadata.json", "{}");
        using var hold = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);

        // Windows refuses a second open; elsewhere the share mode is not enforced, so only require that nothing is thrown.
        var read = SidecarFile.Read(path);

        if (OperatingSystem.IsWindows())
        {
            Assert.Null(read);
        }
    }
}
