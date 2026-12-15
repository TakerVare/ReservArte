namespace ReservArte.Application.DTOs.Reminders;

/// <summary>
/// Configuración de un recordatorio (RA-869d7f5wx).
/// </summary>
public sealed record ReminderConfigurationDto(
    int Id,
    int ReminderOrder,
    int HoursBeforeAppointment,
    string Channel,
    bool IsActive,
    TimeOnly? AllowedSendStartTime,
    TimeOnly? AllowedSendEndTime,
    int MessageTemplateId,
    string MessageTemplateName
);

/// <summary>
/// Cuerpo de la petición de actualización de una configuración de recordatorio.
/// </summary>
public sealed record UpdateReminderConfigurationRequest(
    int HoursBeforeAppointment,
    string Channel,
    bool IsActive,
    TimeOnly? AllowedSendStartTime,
    TimeOnly? AllowedSendEndTime
);

/// <summary>
/// Registro de un envío de recordatorio (RA-869d7f5wx).
/// </summary>
public sealed record ReminderLogDto(
    int Id,
    int AppointmentId,
    DateTime AppointmentStart,
    string CustomerName,
    string Channel,
    string Status,
    DateTime? SentAt,
    string? ErrorMessage,
    DateTime CreatedAt
);
