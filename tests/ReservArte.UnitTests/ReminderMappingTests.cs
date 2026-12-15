using AwesomeAssertions;
using ReservArte.Application.DTOs.Reminders;
using ReservArte.Application.Mapping;
using ReservArte.Domain.Entities;
using Xunit;

namespace ReservArte.UnitTests;

/// <summary>
/// Mapeo de la configuración de un recordatorio a su DTO (`1an3cktg5x9`), con el mismo criterio que
/// <see cref="MappingCharacterizationTests"/>: entidad con todo relleno y DTO esperado escrito entero.
/// Tests de aceptación escritos por Claude (H-69): el implementador no los modifica.
/// </summary>
public class ReminderMappingTests
{
    [Fact]
    public void La_configuracion_lleva_todos_sus_campos_y_el_nombre_de_la_plantilla()
    {
        var source = new ReminderConfiguration
        {
            Id = 7,
            OrganizationId = Guid.NewGuid(),
            ReminderOrder = 2,
            HoursBeforeAppointment = 36,
            Channel = ReminderChannels.Both,
            IsActive = false,
            MessageTemplateId = 11,
            AllowedSendStartTime = new TimeOnly(8, 15),
            AllowedSendEndTime = new TimeOnly(19, 45),
            CreatedAt = new DateTime(2031, 1, 2, 3, 4, 5, DateTimeKind.Utc),
            UpdatedAt = new DateTime(2031, 2, 3, 4, 5, 6, DateTimeKind.Utc),
            MessageTemplate = new MessageTemplate { Id = 11, Name = "Plantilla de prueba" },
        };

        ReminderMapper.ToDto(source).Should().Be(new ReminderConfigurationDto(
            Id: 7,
            ReminderOrder: 2,
            HoursBeforeAppointment: 36,
            Channel: "both",
            IsActive: false,
            AllowedSendStartTime: new TimeOnly(8, 15),
            AllowedSendEndTime: new TimeOnly(19, 45),
            MessageTemplateId: 11,
            MessageTemplateName: "Plantilla de prueba"));
    }

    [Fact]
    public void Sin_franja_las_horas_salen_nulas()
    {
        var source = new ReminderConfiguration
        {
            Id = 1,
            ReminderOrder = 1,
            HoursBeforeAppointment = 24,
            Channel = ReminderChannels.Email,
            MessageTemplateId = 3,
            MessageTemplate = new MessageTemplate { Id = 3, Name = "Email" },
        };

        var dto = ReminderMapper.ToDto(source);

        dto.AllowedSendStartTime.Should().BeNull();
        dto.AllowedSendEndTime.Should().BeNull();
    }
}
