using ReservArte.Application.DTOs.Reminders;
using ReservArte.Domain.Entities;
using Riok.Mapperly.Abstractions;

namespace ReservArte.Application.Mapping;

/// <summary>
/// Mapeos de los recordatorios del centro (RA-869d7f5wx). Solo entidad → DTO:
/// el nombre de la plantilla sale de su navegación y lo que no se expone se
/// ignora a mano (RMG020 es un error).
/// </summary>
[Mapper]
public static partial class ReminderMapper
{
    [MapProperty(
        [nameof(ReminderConfiguration.MessageTemplate), nameof(MessageTemplate.Name)],
        nameof(ReminderConfigurationDto.MessageTemplateName))]
    [MapperIgnoreSource(nameof(ReminderConfiguration.OrganizationId))]
    [MapperIgnoreSource(nameof(ReminderConfiguration.Organization))]
    [MapperIgnoreSource(nameof(ReminderConfiguration.CreatedAt))]
    [MapperIgnoreSource(nameof(ReminderConfiguration.UpdatedAt))]
    public static partial ReminderConfigurationDto ToDto(ReminderConfiguration source);

    [MapPropertyFromSource(nameof(ReminderLogDto.CustomerName), Use = nameof(CustomerName))]
    [MapperIgnoreSource(nameof(ReminderLog.OrganizationId))]
    [MapperIgnoreSource(nameof(ReminderLog.Organization))]
    [MapperIgnoreSource(nameof(ReminderLog.ReminderConfigurationId))]
    [MapperIgnoreSource(nameof(ReminderLog.ReminderConfiguration))]
    [MapperIgnoreSource(nameof(ReminderLog.ExternalMessageId))]
    [MapperIgnoreSource(nameof(ReminderLog.UpdatedAt))]
    [MapperIgnoreSource(nameof(ReminderLog.Appointment))]
    public static partial ReminderLogDto ToDto(ReminderLog source, DateTime appointmentStart);

    /// <summary>
    /// Nombre completo de la clienta de la cita, sin el hueco si falta un
    /// apellido. Exige la cita y su clienta cargadas (las trae el repositorio).
    /// </summary>
    private static string CustomerName(ReminderLog log) =>
        $"{log.Appointment.Customer.FirstName} {log.Appointment.Customer.LastName}".Trim();
}
