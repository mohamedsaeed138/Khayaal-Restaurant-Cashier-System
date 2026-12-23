using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Khayaal.Infrastructure.Persistence;

/// <summary>Warns about slow commands. Parameter values are never logged.</summary>
public sealed class SlowQueryInterceptor(ILogger<SlowQueryInterceptor> logger) : DbCommandInterceptor
{
    private static readonly TimeSpan Limit = TimeSpan.FromMilliseconds(500);

    private void Check(DbCommand command, CommandExecutedEventData data)
    {
        if (data.Duration > Limit) logger.LogWarning("Slow database command: {ElapsedMs} ms. {Sql}", (int)data.Duration.TotalMilliseconds, command.CommandText);
    }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData data, DbDataReader result, CancellationToken ct = default)
    { Check(command, data); return new(result); }

    public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData data, int result, CancellationToken ct = default)
    { Check(command, data); return new(result); }
}
