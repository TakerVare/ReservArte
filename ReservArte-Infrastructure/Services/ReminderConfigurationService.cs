using ReservArte.Application.Common;
using ReservArte.Application.DTOs.Reminders;
using ReservArte.Application.Interfaces;
using ReservArte.Application.Mapping;
using ReservArte.Domain.Common;
using ReservArte.Domain.Entities;
using ReservArte.Domain.Interfaces;
using ReservArte.Shared.Api;

namespace ReservArte.Infrastructure.Services;

/// <summary>
/// Lectura y edición de los recordatorios del centro de la petición (RA-869d7f5wx):
/// la lista completa, activos e inactivos, en el orden que fija el repositorio, la
/// actualización de antelación, canal, estado y franja de un recordatorio, y el
/// historial de avisos del centro (`1an3cktg5xb`).
/// </summary>
public class ReminderConfigurationService : IReminderConfigurationService
{
    private readonly IReminderRepository _reminders;
    private readonly ICurrentOrganizationService _currentOrganization;
    private readonly IBusinessClock _businessClock;

    public ReminderConfigurationService(
        IReminderRepository reminders,
        ICurrentOrganizationService currentOrganization,
        IBusinessClock businessClock)
    {
        _reminders = reminders;
        _currentOrganization = currentOrganization;
        _businessClock = businessClock;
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

    public async Task<Result<PagedResult<ReminderLogDto>>> GetLogsAsync(
        string? status, string? channel, DateTime? from, DateTime? to,
        int page, int pageSize, CancellationToken ct = default)
    {
        if (!_currentOrganization.IsResolved)
        {
            return TenantNotResolved<PagedResult<ReminderLogDto>>();
        }

        if (status is not null && !ReminderLogStatuses.All.Contains(status))
        {
            return InvalidFilter<PagedResult<ReminderLogDto>>(
                "status", "UnknownStatus", "Estado no válido; los admitidos son los estados de un aviso.");
        }

        // `both` no vale como filtro: cada aviso sale por un canal concreto.
        if (channel is not null && !ReminderChannels.Single.Contains(channel))
        {
            return InvalidFilter<PagedResult<ReminderLogDto>>(
                "channel", "UnknownChannel", "Canal no válido; cada aviso sale por email o por whatsapp.");
        }

        // RA-869f8pmnm: el enlazado de la query deja en UTC las fechas con zona y como
        // Unspecified las que llegan sin ella; esas son ambiguas y se rechazan.
        foreach (var (value, field) in new[] { (from, "from"), (to, "to") })
        {
            if (value is { Kind: not DateTimeKind.Utc })
            {
                return InvalidFilter<PagedResult<ReminderLogDto>>(
                    field, "MissingTimeZone",
                    "La fecha debe incluir la zona horaria (por ejemplo, 2031-01-10T09:00:00Z).");
            }
        }

        // Sin zona resuelta en esta máquina, la hora de la cita se toma como UTC.
        var timeZone = await _businessClock.FindTimeZoneAsync(ct);

        var paged = await _reminders.GetLogsPageAsync(status, channel, from, to, page, pageSize, ct);

        var items = paged.Items
            .Select(log =>
            {
                var local = log.Appointment.AppointmentDate.ToDateTime(log.Appointment.StartTime);
                var appointmentStart = timeZone is null
                    ? DateTime.SpecifyKind(local, DateTimeKind.Utc)
                    : TimeZoneInfo.ConvertTimeToUtc(local, timeZone);

                return ReminderMapper.ToDto(log, appointmentStart);
            })
            .ToList();

        return Result<PagedResult<ReminderLogDto>>.Ok(new PagedResult<ReminderLogDto>
        {
            Items = items,
            TotalCount = paged.TotalCount,
            Page = paged.Page,
            PageSize = paged.PageSize,
        });
    }

    private static Result<T> TenantNotResolved<T>() =>
        Result<T>.Fail(
            ErrorCodes.OrgTenantNotResolved,
            "No se ha podido resolver la organización de la petición.");

    private static Result<T> InvalidFilter<T>(string field, string code, string message) =>
        Result<T>.Fail(
            ErrorCodes.GenValidationFailed,
            "Filtro no válido.",
            new[]
            {
                new ApiErrorDetail
                {
                    Field = field,
                    Code = code,
                    Message = message,
                },
            });
}
