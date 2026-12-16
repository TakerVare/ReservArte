using AwesomeAssertions;
using ReservArte.Application.DTOs.Reminders;
using ReservArte.Application.Mapping;
using ReservArte.Domain.Entities;
using Xunit;

namespace ReservArte.UnitTests;

/// <summary>
/// Mapeo de un aviso a su DTO (`1an3cktg5xb`): la hora de la cita en UTC la calcula el servicio con
/// la zona del centro y llega al mapeador como parámetro. Entidad con todo relleno y DTO esperado
/// escrito entero. Tests de aceptación escritos por Claude (H-69): el implementador no los modifica.
/// </summary>
public class ReminderLogMappingTests
{
    [Fact]
    public void El_aviso_lleva_la_hora_de_la_cita_recibida_y_el_nombre_de_la_clienta()
    {
        var start = new DateTime(2031, 7, 14, 8, 0, 0, DateTimeKind.Utc);
        var source = new ReminderLog
        {
            Id = 9,
            OrganizationId = Guid.NewGuid(),
            AppointmentId = 21,
            ReminderConfigurationId = 4,
            Channel = ReminderChannels.WhatsApp,
            Status = ReminderLogStatuses.Failed,
            SentAt = new DateTime(2031, 7, 13, 8, 1, 0, DateTimeKind.Utc),
            ExternalMessageId = "wamid.1",
            ErrorMessage = "Número no válido",
            CreatedAt = new DateTime(2031, 7, 13, 8, 0, 0, DateTimeKind.Utc),
            UpdatedAt = new DateTime(2031, 7, 13, 8, 2, 0, DateTimeKind.Utc),
            Appointment = new Appointment
            {
                Id = 21,
                AppointmentDate = new DateOnly(2031, 7, 14),
                StartTime = new TimeOnly(10, 0),
                Customer = new Customer { FirstName = "Lucía", LastName = "Martín" },
            },
        };

        ReminderMapper.ToDto(source, start).Should().Be(new ReminderLogDto(
            Id: 9,
            AppointmentId: 21,
            AppointmentStart: start,
            CustomerName: "Lucía Martín",
            Channel: "whatsapp",
            Status: "failed",
            SentAt: new DateTime(2031, 7, 13, 8, 1, 0, DateTimeKind.Utc),
            ErrorMessage: "Número no válido",
            CreatedAt: new DateTime(2031, 7, 13, 8, 0, 0, DateTimeKind.Utc)));
    }
}
