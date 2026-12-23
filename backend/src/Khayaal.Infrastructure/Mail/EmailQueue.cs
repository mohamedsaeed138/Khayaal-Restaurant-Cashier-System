using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Khayaal.Infrastructure.Mail;

/// <summary>Email work that nobody waits for. A restart drops what is still queued; people can simply ask again.</summary>
public sealed class EmailQueue(IServiceScopeFactory scopes, ILogger<EmailQueue> logger) : BackgroundService
{
    private readonly Channel<Func<IServiceProvider, CancellationToken, Task>> _work =
        Channel.CreateBounded<Func<IServiceProvider, CancellationToken, Task>>(200);

    public void Add(Func<IServiceProvider, CancellationToken, Task> work)
    {
        if (!_work.Writer.TryWrite(work)) logger.LogError("The email queue is full, so an email was dropped");
    }

    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        await foreach (var work in _work.Reader.ReadAllAsync(stopping))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await work(scope.ServiceProvider, stopping);
            }
            catch (Exception e) when (e is not OperationCanceledException || !stopping.IsCancellationRequested) { logger.LogError(e, "An email could not be sent"); }
        }
    }
}
