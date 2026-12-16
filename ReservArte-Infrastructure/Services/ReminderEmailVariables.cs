using System.Globalization;
using ReservArte.Domain.Entities;

namespace ReservArte.Infrastructure.Services;

/// <summary>
/// Calcula las variables de la plantilla de email de recordatorio. Función pura.
/// </summary>
public static class ReminderEmailVariables
{
    /// <summary>
    /// Devuelve las siete variables que necesita la plantilla: nombres de la clienta
    /// y de la empleada, nombre del centro, fecha y hora de la cita (en hora local,
    /// sin convertir zonas) y los enlaces de confirmación y cancelación con sus tokens.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Build(
        Appointment appointment,
        string organizationName,
        string frontendBaseUrl,
        string confirmToken,
        string cancelToken)
    {
        var customerName = $"{appointment.Customer.FirstName} {appointment.Customer.LastName}".Trim();
        var employeeName = $"{appointment.Employee.FirstName} {appointment.Employee.LastName}".Trim();

        var appointmentDate = appointment.AppointmentDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        var appointmentTime = appointment.StartTime.ToString("HH:mm", CultureInfo.InvariantCulture);

        var baseWithoutTrailingSlash = frontendBaseUrl.TrimEnd('/');
        var confirmUrl = $"{baseWithoutTrailingSlash}/cita/enlace?token={Uri.EscapeDataString(confirmToken)}";
        var cancelUrl = $"{baseWithoutTrailingSlash}/cita/enlace?token={Uri.EscapeDataString(cancelToken)}";

        return new Dictionary<string, string>
        {
            { "customerName", customerName },
            { "employeeName", employeeName },
            { "organizationName", organizationName },
            { "appointmentDate", appointmentDate },
            { "appointmentTime", appointmentTime },
            { "confirmUrl", confirmUrl },
            { "cancelUrl", cancelUrl },
        };
    }
}
