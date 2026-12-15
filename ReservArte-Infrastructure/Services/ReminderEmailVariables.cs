using System.Net;
using ReservArte.Domain.Entities;

namespace ReservArte.Infrastructure.Services;

/// <summary>
/// Variables del email de recordatorio. Función pura.
/// </summary>
public static class ReminderEmailVariables
{
    /// <summary>
    /// Calcula las variables del email de recordatorio a partir de la cita.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Build(
        Appointment appointment,
        string organizationName,
        string frontendBaseUrl,
        string confirmToken,
        string cancelToken)
    {
        return new Dictionary<string, string>
        {
            ["customerName"] = appointment.Customer?.FirstName ?? string.Empty,
            ["employeeName"] = appointment.Employee?.FirstName ?? string.Empty,
            ["organizationName"] = organizationName,
            ["appointmentDate"] = appointment.AppointmentDate.ToString("dd/MM/yyyy"),
            ["appointmentTime"] = appointment.StartTime.ToString("HH:mm"),
            ["confirmUrl"] = $"{frontendBaseUrl.TrimEnd('/')}/cita/enlace?token={Uri.EscapeDataString(confirmToken)}",
            ["cancelUrl"] = $"{frontendBaseUrl.TrimEnd('/')}/cita/enlace?token={Uri.EscapeDataString(cancelToken)}"
        };
    }
}
