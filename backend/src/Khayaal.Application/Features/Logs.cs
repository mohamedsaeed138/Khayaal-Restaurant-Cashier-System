namespace Khayaal.Application.Features;

public sealed record LogEntry(DateTime AtUtc, string Level, string Message, string? Exception, string? TraceId, string? User, string? Source, IReadOnlyDictionary<string, string> Properties);

public sealed class LogQuery : ListQuery
{
    public string? Level { get; set; }
    public string? User { get; set; }
}

public interface ILogReader
{
    Task<PagedResult<LogEntry>> ReadAsync(LogQuery q, CancellationToken ct);
}

public interface IExcelExporter
{
    byte[] Export(string sheet, bool rightToLeft, IReadOnlyList<string> headers, IEnumerable<object?[]> rows);
}
