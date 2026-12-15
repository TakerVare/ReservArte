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
}
