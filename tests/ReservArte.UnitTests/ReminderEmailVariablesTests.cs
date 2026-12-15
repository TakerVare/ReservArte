using System.Net;
using AwesomeAssertions;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Services;
using Xunit;

namespace ReservArte.UnitTests;

public class ReminderEmailVariablesTests
{
    [Fact]
    public void Lleva_el_nombre_de_la_clienta_la_empleada_y_el_centro()
    {
        var appointment = new Appointment
        {
            Customer = new Customer { FirstName = "María" },
            Employee = new Employee { FirstName = "Ana" }
        };

        var variables = ReminderEmailVariables.Build(
            appointment,
            "Centro de Belleza",
            "https://app.reservarte.es",
            "confirm-token-123",
            "cancel-token-456");

        variables["customerName"].Should().Be("María");
        variables["employeeName"].Should().Be("Ana");
        variables["organizationName"].Should().Be("Centro de Belleza");
    }

    [Fact]
    public void Formatea_la_fecha_y_la_hora_de_la_cita()
    {
        var appointment = new Appointment
        {
            AppointmentDate = new DateOnly(2031, 7, 15),
            StartTime = new TimeOnly(14, 30),
            Customer = new Customer { FirstName = "María" },
            Employee = new Employee { FirstName = "Ana" }
        };

        var variables = ReminderEmailVariables.Build(
            appointment,
            "Centro de Belleza",
            "https://app.reservarte.es",
            "confirm-token-123",
            "cancel-token-456");

        variables["appointmentDate"].Should().Be("15/07/2031");
        variables["appointmentTime"].Should().Be("14:30");
    }

    [Fact]
    public void Los_enlaces_llevan_cada_uno_su_token()
    {
        var appointment = new Appointment
        {
            Customer = new Customer { FirstName = "María" },
            Employee = new Employee { FirstName = "Ana" }
        };

        var variables = ReminderEmailVariables.Build(
            appointment,
            "Centro de Belleza",
            "https://app.reservarte.es",
            "confirm-token-123",
            "cancel-token-456");

        variables["confirmUrl"].Should().Be("https://app.reservarte.es/cita/enlace?token=confirm-token-123");
        variables["cancelUrl"].Should().Be("https://app.reservarte.es/cita/enlace?token=cancel-token-456");
    }

    [Fact]
    public void Quita_la_barra_final_de_la_URL_base()
    {
        var appointment = new Appointment
        {
            Customer = new Customer { FirstName = "María" },
            Employee = new Employee { FirstName = "Ana" }
        };

        var variables = ReminderEmailVariables.Build(
            appointment,
            "Centro de Belleza",
            "https://app.reservarte.es/",
            "confirm-token-123",
            "cancel-token-456");

        variables["confirmUrl"].Should().Be("https://app.reservarte.es/cita/enlace?token=confirm-token-123");
        variables["cancelUrl"].Should().Be("https://app.reservarte.es/cita/enlace?token=cancel-token-456");
    }
}
