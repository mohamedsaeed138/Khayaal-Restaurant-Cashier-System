using Khayaal.Application;
using Khayaal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Khayaal.Infrastructure.Storage;

/// <summary>Once a day, removes photos no item points to, such as one left by a crash between writing the file and saving the item.</summary>
public sealed class UnusedPhotoCleanup(StorageRoot root, IServiceScopeFactory scopes, TimeProvider clock, ILogger<UnusedPhotoCleanup> logger) : BackgroundService
{
    // A younger file may belong to an upload that is still being saved.
    private static readonly TimeSpan MinAge = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromDays(1), clock);
        do
        {
            try { await SweepAsync(stopping); }
            catch (Exception e) when (e is not OperationCanceledException) { logger.LogError(e, "The photo cleanup failed and will run again tomorrow"); }
        }
        while (await timer.WaitForNextTickAsync(stopping));
    }

    public async Task<int> SweepAsync(CancellationToken ct)
    {
        var limit = clock.GetUtcNow().UtcDateTime - MinAge;
        var old = new DirectoryInfo(root.MenuPhotos).EnumerateFiles("*.webp", SearchOption.AllDirectories).Where(f => f.LastWriteTimeUtc < limit).ToList();
        if (old.Count == 0) return 0;

        await using var scope = scopes.CreateAsyncScope();
        // Archived items count: restoring one must bring its photo back.
        var used = await scope.ServiceProvider.GetRequiredService<AppDbContext>().MenuItems.WithDeleted()
            .Where(i => i.PhotoName != null).Select(i => i.Id + "/" + i.PhotoName).ToHashSetAsync(StringComparer.OrdinalIgnoreCase, ct);
        var deleted = 0;
        foreach (var file in old.Where(f => !used.Contains($"{f.Directory!.Name}/{f.Name}")))
        {
            try { file.Delete(); deleted++; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { logger.LogWarning(e, "Could not delete the unused photo {Photo}", file.Name); }
        }
        if (deleted > 0) logger.LogInformation("Deleted {Count} unused menu photos", deleted);
        return deleted;
    }
}
