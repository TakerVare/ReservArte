using AwesomeAssertions;
using ReservArte.Application.Mapping;
using ReservArte.Domain.Entities;
using Xunit;

namespace ReservArte.UnitTests;

/// <summary>
/// La asistencia confirmada por la clienta (`1an3cktfxwm`, H-54) sale en los tres DTO de cita: el de
/// las transiciones, el de la agenda y el de la ficha. Tests de aceptación escritos por Claude (H-69):
/// el implementador no los modifica.
/// </summary>
public class AppointmentAttendanceMappingTests
{
    private static readonly DateTime ConfirmedAt = new(2031, 3, 2, 18, 30, 0, DateTimeKind.Utc);

    private static Appointment Cita(DateTime? attendanceConfirmedAt) => new()
    {
        Id = 5,
        AppointmentDate = new DateOnly(2031, 3, 3),
        StartTime = new TimeOnly(10, 0),
        EndTime = new TimeOnly(10, 45),
        Status = AppointmentStatuses.Confirmed,
        AttendanceConfirmedAt = attendanceConfirmedAt,
        Customer = new Customer { FirstName = "Lucía", LastName = "Martín" },
        Employee = new Employee { FirstName = "Ana", LastName = "Gil" },
    };

    [Fact]
    public void Los_tres_DTO_de_cita_llevan_cuando_confirmo_la_clienta()
    {
        var cita = Cita(ConfirmedAt);

        AppointmentMapper.ToDto(cita).AttendanceConfirmedAt.Should().Be(ConfirmedAt);
        AppointmentMapper.ToSummaryDto(cita).AttendanceConfirmedAt.Should().Be(ConfirmedAt);
        AppointmentMapper.ToDetailDto(cita).AttendanceConfirmedAt.Should().Be(ConfirmedAt);
    }

    [Fact]
    public void Sin_confirmar_sale_nulo()
    {
        var cita = Cita(null);

        AppointmentMapper.ToDto(cita).AttendanceConfirmedAt.Should().BeNull();
        AppointmentMapper.ToSummaryDto(cita).AttendanceConfirmedAt.Should().BeNull();
        AppointmentMapper.ToDetailDto(cita).AttendanceConfirmedAt.Should().BeNull();
    }
}
