using ReservArte.Application.Common;
using ReservArte.Application.DTOs.Reminders;
using ReservArte.Application.Interfaces;
using ReservArte.Application.Mapping;
using ReservArte.Domain.Interfaces;
using ReservArte.Shared.Api;

namespace ReservArte.Infrastructure.Services;

/// <summary>
/// Lectura y edición de los recordatorios del centro de la petición (RA-869d7f5wx):
/// la lista completa, activos e inactivos, en el orden que fija el repositorio, y la
/// actualización de antelación, canal, estado y franja de un recordatorio.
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
            return TenantNotResolved<IReadOnlyList<ReminderConfigurationDto>>();
        }

        var configurations = await _reminders.GetConfigurationsAsync(ct);

        return Result<IReadOnlyList<ReminderConfigurationDto>>.Ok(
            configurations.Select(ReminderMapper.ToDto).ToList());
    }

    public async Task<Result<ReminderConfigurationDto>> UpdateAsync(
        int id, UpdateReminderConfigurationRequest request, CancellationToken ct = default)
    {
        if (!_currentOrganization.IsResolved)
        {
            return TenantNotResolved<ReminderConfigurationDto>();
        }

        var configuration = await _reminders.GetConfigurationForUpdateAsync(id, ct);
        if (configuration is null)
        {
            return Result<ReminderConfigurationDto>.Fail(
                ErrorCodes.GenNotFound, $"No existe el recordatorio con id {id} en este centro.");
        }

        configuration.HoursBeforeAppointment = request.HoursBeforeAppointment;
        configuration.Channel = request.Channel;
        configuration.IsActive = request.IsActive;
        configuration.AllowedSendStartTime = request.AllowedSendStartTime;
        configuration.AllowedSendEndTime = request.AllowedSendEndTime;
        configuration.UpdatedAt = DateTime.UtcNow;

        await _reminders.SaveChangesAsync(ct);

        return Result<ReminderConfigurationDto>.Ok(ReminderMapper.ToDto(configuration));
    }

    private static Result<T> TenantNotResolved<T>() =>
        Result<T>.Fail(
            ErrorCodes.OrgTenantNotResolved,
            "No se ha podido resolver la organización de la petición.");
}
