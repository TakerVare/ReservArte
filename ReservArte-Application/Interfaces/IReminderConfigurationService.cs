using ReservArte.Application.Common;
using ReservArte.Application.DTOs.Reminders;
using ReservArte.Domain.Common;

namespace ReservArte.Application.Interfaces;

/// <summary>
/// Recordatorios del centro de la petición (RA-869d7f5wx): la lista completa,
/// activos e inactivos, por orden, con el nombre de su plantilla.
/// </summary>
public interface IReminderConfigurationService
{
    Task<Result<IReadOnlyList<ReminderConfigurationDto>>> GetAllAsync(CancellationToken ct = default);

    Task<Result<ReminderConfigurationDto>> UpdateAsync(
        int id, UpdateReminderConfigurationRequest request, CancellationToken ct = default);

    /// <summary>
    /// Historial de avisos del centro (`1an3cktg5xb`): paginado, filtrado por estado,
    /// canal y rango de creación en UTC semiabierto [from, to), del más reciente al más
    /// antiguo. Las fechas sin zona dan 400; el canal `both` no vale (cada aviso es de
    /// un canal).
    /// </summary>
    Task<Result<PagedResult<ReminderLogDto>>> GetLogsAsync(
        string? status, string? channel, DateTime? from, DateTime? to,
        int page, int pageSize, CancellationToken ct = default);
}
