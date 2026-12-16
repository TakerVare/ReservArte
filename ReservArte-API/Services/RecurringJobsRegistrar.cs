using Hangfire;
using Hangfire.Common;
using Microsoft.Extensions.Hosting;
using ReservArte.Infrastructure.Jobs;

namespace ReservArte.API.Services;

/// <summary>
/// Programa los jobs recurrentes de Hangfire al arrancar la API: la limpieza
/// de tokens de enlace de confirmación, cada día a las 03:00 UTC.
/// </summary>
public class RecurringJobsRegistrar : IHostedService
{
    private readonly IRecurringJobManager _manager;

    public RecurringJobsRegistrar(IRecurringJobManager manager)
    {
        _manager = manager;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _manager.AddOrUpdate(
            ConfirmationTokenCleanupJob.RecurringJobId,
            new Job(typeof(ConfirmationTokenCleanupJob).GetMethod(nameof(ConfirmationTokenCleanupJob.RunAsync))!, [CancellationToken.None]),
            ConfirmationTokenCleanupJob.Cron,
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
