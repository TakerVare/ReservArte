using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ReservArte.Infrastructure.Persistence;

namespace ReservArte.Infrastructure.Jobs;

/// <summary>
/// Limpieza de los tokens de los enlaces de confirmación y cancelación
/// (RA-1an3cktfxwv): borra, de todos los centros, los caducados hace más de
/// siete días o los usados hace más de siete días. Corre sin petición y sin
/// tenant, así que entra en el ámbito de sistema — la única forma de ver más
/// de un centro — y borra en una sola instrucción, sin cargar los tokens en
/// memoria.
/// </summary>
public class ConfirmationTokenCleanupJob
{
    /// <summary>Identificador del job recurrente en Hangfire.</summary>
    public const string RecurringJobId = "confirmation-token-cleanup";

    /// <summary>Diario, a las 03:00 del servidor.</summary>
    public const string Cron = "0 3 * * *";

    /// <summary>Cuánto tiempo se conservan los tokens caducados o usados.</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromDays(7);

    private readonly AppDbContext _context;
    private readonly TimeProvider _clock;
    private readonly ILogger<ConfirmationTokenCleanupJob> _logger;

    public ConfirmationTokenCleanupJob(
        AppDbContext context,
        TimeProvider clock,
        ILogger<ConfirmationTokenCleanupJob> logger)
    {
        _context = context;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>
    /// Borra los tokens con más de <see cref="Retention"/> desde su caducidad
    /// o, si se usaron, desde su uso, y devuelve cuántos ha borrado.
    /// </summary>
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var cutoff = _clock.GetUtcNow().UtcDateTime - Retention;

        using var scope = _context.EnterSystemScope(
            "ConfirmationTokenCleanupJob: borra de todos los centros los tokens caducados o usados hace más de 7 días");
        var deleted = await _context.ConfirmationTokens
            .Where(t => t.ExpiresAt < cutoff || (t.UsedAt != null && t.UsedAt < cutoff))
            .ExecuteDeleteAsync(cancellationToken);

        _logger.LogInformation(
            "Limpieza de tokens de enlace: {Deleted} tokens caducados o usados antes de {Cutoff} eliminados.",
            deleted,
            cutoff.ToString("u"));
        return deleted;
    }
}
