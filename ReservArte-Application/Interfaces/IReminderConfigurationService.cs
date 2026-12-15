using ReservArte.Application.Common;
using ReservArte.Application.DTOs.Reminders;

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
}
