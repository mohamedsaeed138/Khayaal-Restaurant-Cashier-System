using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Khayaal.Application;
using Khayaal.Application.Features;

namespace Khayaal.Infrastructure.Services;

public sealed record LogFolder(string Path);

/// <summary>Reads the daily JSON log files. Without dates it covers today and yesterday; it never covers more than 31 days.</summary>
public sealed partial class LogReader(LogFolder folder, TimeProvider clock) : ILogReader
{
    private const int MaxMatches = 5000;

    public async Task<PagedResult<LogEntry>> ReadAsync(LogQuery q, CancellationToken ct)
    {
        var to = q.To?.UtcDateTime ?? clock.GetUtcNow().UtcDateTime.AddMinutes(1);
        var from = q.From?.UtcDateTime ?? to.AddDays(-1);
        if (to - from > TimeSpan.FromDays(31)) from = to.AddDays(-31);

        var matches = new List<LogEntry>();
        var files = Directory.Exists(folder.Path) ? new DirectoryInfo(folder.Path).GetFiles("khayaal-*.json").OrderByDescending(f => f.Name) : Enumerable.Empty<FileInfo>();
        foreach (var file in files.Where(f => FileDay(f.Name) is { } day && day >= from.Date.AddDays(-1) && day <= to.Date.AddDays(1)))
        {
            var found = new Queue<LogEntry>();
            await using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            while (await reader.ReadLineAsync(ct) is { } line)
            {
                if (Parse(line) is not { } e || e.AtUtc < from || e.AtUtc >= to || !Matches(e, q, line)) continue;
                found.Enqueue(e);
                if (found.Count > MaxMatches) found.Dequeue();
            }
            matches.AddRange(found.Reverse());
            if (matches.Count >= MaxMatches) break;
        }
        matches = [.. matches.OrderByDescending(e => e.AtUtc)];
        var size = q.PageSize is >= 1 and <= ListQuery.MaxSize ? q.PageSize.Value : ListQuery.DefaultSize;
        var page = Math.Clamp(q.Page ?? 1, 1, int.MaxValue / size);
        return new([.. matches.Skip((page - 1) * size).Take(size)], matches.Count, page, size);
    }

    private static bool Matches(LogEntry e, LogQuery q, string line) =>
        (string.IsNullOrEmpty(q.Level) || string.Equals(e.Level, q.Level, StringComparison.OrdinalIgnoreCase))
        && (string.IsNullOrWhiteSpace(q.User) || e.User?.Contains(q.User.Trim(), StringComparison.OrdinalIgnoreCase) == true)
        && (string.IsNullOrWhiteSpace(q.Search) || line.Contains(q.Search.Trim(), StringComparison.OrdinalIgnoreCase) || e.Message.Contains(q.Search.Trim(), StringComparison.OrdinalIgnoreCase));

    private static LogEntry? Parse(string line)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            var props = root.EnumerateObject().Where(p => !p.Name.StartsWith('@')).ToDictionary(p => p.Name, p => p.Value.ToString());
            string? Get(string name) => root.TryGetProperty(name, out var v) ? v.ToString() : null;
            return new(root.GetProperty("@t").GetDateTime().ToUniversalTime(), Get("@l") ?? "Information", Get("@m") ?? "", Get("@x"), Get("@tr"),
                props.GetValueOrDefault("User"), props.GetValueOrDefault("SourceContext"), props);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or FormatException or InvalidOperationException) { return null; } // half-written last line
    }

    private static DateTime? FileDay(string name) =>
        DayInName().Match(name) is { Success: true } m && DateTime.TryParseExact(m.Value, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    [GeneratedRegex(@"\d{8}")]
    private static partial Regex DayInName();
}
