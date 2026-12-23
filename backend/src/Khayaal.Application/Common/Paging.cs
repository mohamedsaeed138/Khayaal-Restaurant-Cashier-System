using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace Khayaal.Application;

public class ListQuery
{
    public const int DefaultSize = 25, MaxSize = 100, ExportSize = 50_000;

    public int? Page { get; set; }
    public int? PageSize { get; set; }
    public string? Search { get; set; }
    public string? SortBy { get; set; }
    public string? SortDir { get; set; }
    public string? Category { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
    public bool? Deleted { get; set; }

    private bool _export;
    public ListQuery ForExport() { _export = true; return this; }

    internal string? Text => string.IsNullOrWhiteSpace(Search) ? null : Search.Trim() is { Length: > 100 } s ? s[..100] : Search.Trim();
    internal string? CategoryFilter => string.IsNullOrWhiteSpace(Category) ? null : Category.Trim();
    internal DateTime? FromUtc => From?.UtcDateTime;
    internal DateTime? ToUtc => To?.UtcDateTime;
    internal bool Descending(bool byDefault) => SortBy is null ? byDefault : string.Equals(SortDir, "desc", StringComparison.OrdinalIgnoreCase);

    internal (int Page, int Size) Window()
    {
        if (_export) return (1, ExportSize);
        var size = PageSize is >= 1 and <= MaxSize ? PageSize.Value : DefaultSize;
        return (Math.Clamp(Page ?? 1, 1, int.MaxValue / size), size);
    }
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize);

/// <summary>The columns a list may be sorted by. Anything else falls back to the default, and the ID always breaks ties.</summary>
public sealed class SortMap<T>(string defaultKey, bool defaultDescending, Expression<Func<T, int>> id)
{
    private readonly Dictionary<string, Func<IQueryable<T>, bool, IOrderedQueryable<T>>> _columns = new(StringComparer.OrdinalIgnoreCase);

    public SortMap<T> Add<TKey>(string key, Expression<Func<T, TKey>> column)
    {
        _columns[key] = (q, desc) => desc ? q.OrderByDescending(column) : q.OrderBy(column);
        return this;
    }

    public IEnumerable<string> Keys => _columns.Keys;

    public IQueryable<T> Apply(IQueryable<T> query, ListQuery q)
    {
        var known = q.SortBy is not null && _columns.ContainsKey(q.SortBy);
        var desc = known ? q.Descending(defaultDescending) : defaultDescending;
        var sorted = _columns[known ? q.SortBy! : defaultKey](query, desc);
        return desc ? sorted.ThenByDescending(id) : sorted.ThenBy(id);
    }
}

public static class PagingExtensions
{
    /// <summary>Filter first, then this counts, sorts, cuts out one page and only then projects, all in the database.</summary>
    public static async Task<PagedResult<TOut>> ToPageAsync<T, TOut>(this IQueryable<T> query, ListQuery q, SortMap<T> sort, Expression<Func<T, TOut>> select, CancellationToken ct)
    {
        var (page, size) = q.Window();
        var total = await query.CountAsync(ct);
        var items = await sort.Apply(query, q).Skip((page - 1) * size).Take(size).Select(select).ToListAsync(ct);
        return new(items, total, page, size);
    }
}
