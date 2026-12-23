using System.Globalization;
using System.Text.RegularExpressions;
using Khayaal.Application;
using Microsoft.Extensions.Logging;

namespace Khayaal.Infrastructure.Storage;

/// <summary>Menu photos as files: menu-photos/{item ID}/{random name}.webp.</summary>
public sealed partial class MenuPhotoStorage(StorageRoot root, ILogger<MenuPhotoStorage> logger) : IMenuPhotoStorage
{
    public async Task<string> SaveAsync(int itemId, byte[] webp, CancellationToken ct)
    {
        var name = $"{Guid.NewGuid():N}.webp";
        var path = Locate(itemId, name)!;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, webp, ct);
        return name;
    }

    public Stream? Open(int itemId, string name)
    {
        try { return Locate(itemId, name) is { } path ? File.OpenRead(path) : null; }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { return null; }
    }

    public void Delete(int itemId, string name)
    {
        if (Locate(itemId, name) is not { } path) return;
        try { File.Delete(path); }
        // Someone may be reading it right now. The cleanup job removes it later.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { logger.LogWarning(e, "Could not delete the photo {Photo} of item {ItemId}", name, itemId); }
    }

    private string? Locate(int itemId, string name) =>
        StoredName().IsMatch(name) ? StorageRoot.Inside(root.MenuPhotos, itemId.ToString(CultureInfo.InvariantCulture), name) : null;

    [GeneratedRegex(@"\A[0-9a-f]{32}\.webp\z")]
    private static partial Regex StoredName();
}
