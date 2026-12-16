using AwesomeAssertions;
using Hangfire;
using Hangfire.Common;
using Moq;
using ReservArte.API.Services;
using ReservArte.Infrastructure.Jobs;
using Xunit;

namespace ReservArte.UnitTests;

/// <summary>
/// Programación de los jobs recurrentes al arrancar la API: la limpieza de tokens de enlace, cada día
/// a las 03:00 UTC, con un id fijo para que reiniciar la API la actualice en vez de duplicarla. Tests
/// de aceptación escritos por Claude (H-69): el implementador no los modifica.
/// </summary>
public class RecurringJobsRegistrarTests
{
    [Fact]
    public async Task Al_arrancar_programa_la_limpieza_de_tokens_cada_dia_a_las_3_UTC()
    {
        var manager = new Mock<IRecurringJobManager>();
        var registrar = new RecurringJobsRegistrar(manager.Object);

        await registrar.StartAsync(CancellationToken.None);

        manager.Verify(m => m.AddOrUpdate(
            "confirmation-token-cleanup",
            It.Is<Job>(j => j.Type == typeof(ConfirmationTokenCleanupJob)
                && j.Method.Name == nameof(ConfirmationTokenCleanupJob.RunAsync)),
            "0 3 * * *",
            It.Is<RecurringJobOptions>(o => o.TimeZone == TimeZoneInfo.Utc)), Times.Once);
        ConfirmationTokenCleanupJob.RecurringJobId.Should().Be("confirmation-token-cleanup");
        ConfirmationTokenCleanupJob.Cron.Should().Be("0 3 * * *");
    }

    [Fact]
    public async Task Parar_no_toca_la_programacion()
    {
        var manager = new Mock<IRecurringJobManager>(MockBehavior.Strict);
        var registrar = new RecurringJobsRegistrar(manager.Object);

        await registrar.StopAsync(CancellationToken.None);

        manager.VerifyNoOtherCalls();
    }
}
