namespace Khayaal.Infrastructure.Storage;

/// <summary>The one folder for files the app keeps. Each kind of file has a fixed folder inside it.</summary>
public sealed class StorageRoot(string path)
{
    public string MenuPhotos => Path.Combine(path, "menu-photos");
    public string Keys => Path.Combine(path, "keys");
    public string Emails => Path.Combine(path, "emails");

    /// <summary>Creates the folders and proves they can be written to, so a wrong setting shows at start and not at the first upload.</summary>
    public void Prepare()
    {
        try
        {
            foreach (var folder in new[] { MenuPhotos, Keys })
            {
                Directory.CreateDirectory(folder);
                var probe = Path.Combine(folder, $".write-test-{Guid.NewGuid():N}");
                File.WriteAllBytes(probe, []);
                File.Delete(probe);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException($"The storage folder '{path}' cannot be written to. Check FileStorage:RootPath and its permissions.", e);
        }
    }

    /// <summary>The full path of a file inside <paramref name="folder"/>, or null if the name would lead anywhere else.</summary>
    public static string? Inside(string folder, params string[] parts)
    {
        var root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine([root, .. parts]));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full : null;
    }
}
