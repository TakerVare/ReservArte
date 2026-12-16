using ReservArte.Application.Common;
using ReservArte.Application.DTOs.Appointments;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Domain.Interfaces;
using ReservArte.Shared.Api;

namespace ReservArte.Infrastructure.Services;

/// <summary>
/// Enlaces del email de recordatorio (RA-869d7f61y, H-54): ver un enlace no
/// cambia nada; ejecutarlo cancela la cita como la clienta o sella la
/// asistencia, y gasta el token.
///
/// No hay sesión de por medio: el token es la credencial, y el tenant de la
/// petición delimita qué tokens se ven (el query filter del repositorio hace
/// el resto). Todos los rechazos —token inexistente, caducado, usado, de otro
/// centro o de una cita que ya no está confirmada— dan el mismo mensaje, para
/// que el enlace no revele por qué no vale.
/// </summary>
public class AppointmentLinkService : IAppointmentLinkService
{
    // Un único mensaje en todos los casos y en los dos métodos: revelar el
    // motivo (caducado, usado, cita no confirmada…) facilitaría probar enlaces
    // ajenos.
    private const string InvalidMessage = "El enlace no es válido.";

    private readonly IReminderRepository _reminders;
    private readonly IAppointmentRepository _appointments;
    private readonly IOrganizationRepository _organizations;
    private readonly ICurrentOrganizationService _currentOrganization;
    private readonly TimeProvider _timeProvider;

    public AppointmentLinkService(
        IReminderRepository reminders,
        IAppointmentRepository appointments,
        IOrganizationRepository organizations,
        ICurrentOrganizationService currentOrganization,
        TimeProvider timeProvider)
    {
        _reminders = reminders;
        _appointments = appointments;
        _organizations = organizations;
        _currentOrganization = currentOrganization;
        _timeProvider = timeProvider;
    }

    public Task<Result<AppointmentLinkDto>> GetAsync(string token, CancellationToken ct = default) =>
        ResolveAsync(token, ct, execute: false);

    public Task<Result<AppointmentLinkDto>> ExecuteAsync(string token, CancellationToken ct = default) =>
        ResolveAsync(token, ct, execute: true);

    private async Task<Result<AppointmentLinkDto>> ResolveAsync(string token, CancellationToken ct, bool execute)
    {
        // Sin tenant resuelto el repositorio no ve ninguna fila: el enlace de
        // otro centro cae por aquí, con el mismo mensaje que todo lo demás.
        if (!_currentOrganization.IsResolved || string.IsNullOrWhiteSpace(token))
        {
            return Invalid();
        }

        var confirmationToken = await _reminders.FindConfirmationTokenAsync(
            ConfirmationTokenFactory.Hash(token), ct);
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var appointment = confirmationToken?.Appointment;
        if (confirmationToken is null
            || confirmationToken.UsedAt is not null
            || confirmationToken.ExpiresAt <= now
            || appointment is null
            || !appointment.IsActive
            || appointment.Status != AppointmentStatuses.Confirmed)
        {
            return Invalid();
        }

        if (execute)
        {
            // Quien cancela es la clienta de la cita: los campos son los de
            // una cancelación de la clienta, pero sin cuenta de por medio.
            if (confirmationToken.Action == ConfirmationTokenActions.Cancel)
            {
                appointment.Status = AppointmentStatuses.CancelledByCustomer;
                appointment.CancelledByType = AppointmentCancelledByTypes.Customer;
                appointment.CancelledById = appointment.CustomerId;
                appointment.CancelledAt = now;
            }
            else
            {
                // Confirmar la asistencia no cambia el estado de la cita.
                appointment.AttendanceConfirmedAt = now;
            }

            confirmationToken.UsedAt = now;
            // `Update` sella `UpdatedAt`; el token ya está en el change tracker
            // del mismo contexto, así que un solo guardado lo persiste todo.
            _appointments.Update(appointment);
            await _reminders.SaveChangesAsync(ct);
        }

        var detail = await _appointments.GetDetailAsync(appointment.Id, ct);
        if (detail is null)
        {
            return Invalid();
        }

        var organization = await _organizations.GetCurrentAsync(ct);

        return Result<AppointmentLinkDto>.Ok(ToDto(confirmationToken, detail, organization?.Name ?? string.Empty));
    }

    private static AppointmentLinkDto ToDto(
        ConfirmationToken confirmationToken,
        Appointment appointment,
        string organizationName)
    {
        var services = string.Join(", ", appointment.ServiceItems
            .OrderBy(item => item.Order)
            .Select(item => item.Service.Name));
        var employee = appointment.Employee;
        var employeeName = $"{employee?.FirstName} {employee?.LastName}".Trim();

        return new AppointmentLinkDto(
            confirmationToken.Action,
            appointment.AppointmentDate,
            appointment.StartTime,
            services,
            employeeName,
            organizationName);
    }

    private static Result<AppointmentLinkDto> Invalid() =>
        Result<AppointmentLinkDto>.Fail(ErrorCodes.AptLinkInvalid, InvalidMessage);
}
