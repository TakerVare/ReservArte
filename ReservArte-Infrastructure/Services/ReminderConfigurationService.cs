using ReservArte.Application.Common;
using ReservArte.Application.DTOs.Reminders;
using ReservArte.Application.Interfaces;
using ReservArte.Application.Mapping;
using ReservArte.Domain.Interfaces;
using ReservArte.Shared.Api;

namespace ReservArte.Infrastructure.Services;

/// <summary>
/// Lectura de los recordatorios del centro de la petición (RA-869d7f5wx):
/// todos, activos e inactivos, en el orden que fija el repositorio.
/// </summary>
public class ReminderConfigurationService : IReminderConfigurationService
{
    private readonly IReminderRepository _reminders;
    private readonly ICurrentOrganizationService _currentOrganization;

    public ReminderConfigurationService(
        IReminderRepository reminders,
        ICurrentOrganizationService currentOrganization)
    {
        _reminders = reminders;
        _currentOrganization = currentOrganization;
    }

    public async Task<Result<IReadOnlyList<ReminderConfigurationDto>>> GetAllAsync(
        CancellationToken ct = default)
    {
        if (!_currentOrganization.IsResolved)
        {
            return TenantNotResolved();
        }

        var configurations = await _reminders.GetConfigurationsAsync(ct);

        return Result<IReadOnlyList<ReminderConfigurationDto>>.Ok(
            configurations.Select(ReminderMapper.ToDto).ToList());
    }

    private static Result<IReadOnlyList<ReminderConfigurationDto>> TenantNotResolved() =>
        Result<IReadOnlyList<ReminderConfigurationDto>>.Fail(
            ErrorCodes.OrgTenantNotResolved,
            "No se ha podido resolver la organización de la petición.");
}
