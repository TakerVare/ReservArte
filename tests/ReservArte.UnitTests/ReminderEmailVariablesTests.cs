using System.Globalization;
using AwesomeAssertions;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Services;
using Xunit;

namespace ReservArte.UnitTests;

/// <summary>
/// Variables del email de recordatorio (`1an3cktgm64`): nombres, fecha y hora de la cita tal como
/// están guardadas (hora del centro) y los dos enlaces con su token escapado. Tests de aceptación
/// escritos por Claude (H-69): el implementador no los modifica.
/// </summary>
public class ReminderEmailVariablesTests
{
    private static Appointment Cita(string customerLast = "Martín") => new()
    {
        AppointmentDate = new DateOnly(2031, 3, 7),
        StartTime = new TimeOnly(9, 5),
        Customer = new Customer { FirstName = "Lucía", LastName = customerLast },
        Employee = new Employee { FirstName = "Ana", LastName = "Gil" },
    };

    private static IReadOnlyDictionary<string, string> Build(
        Appointment? cita = null, string baseUrl = "https://mtb.masquecitas.com", string confirm = "c-1", string cancel = "x-2") =>
        ReminderEmailVariables.Build(cita ?? Cita(), "More Than Brows", baseUrl, confirm, cancel);

    [Fact]
    public void Devuelve_exactamente_las_siete_variables()
    {
        Build().Keys.Should().BeEquivalentTo(
            "customerName", "employeeName", "organizationName", "appointmentDate", "appointmentTime", "confirmUrl", "cancelUrl");
    }

    [Fact]
    public void Lleva_el_nombre_de_la_clienta_la_empleada_y_el_centro()
    {
        var variables = Build();

        variables["customerName"].Should().Be("Lucía Martín");
        variables["employeeName"].Should().Be("Ana Gil");
        variables["organizationName"].Should().Be("More Than Brows");
    }

    [Fact]
    public void Sin_apellido_el_nombre_no_lleva_espacio_al_final()
    {
        Build(Cita(customerLast: ""))["customerName"].Should().Be("Lucía");
    }

    [Fact]
    public void Formatea_la_fecha_y_la_hora_de_la_cita_sin_convertir_zonas()
    {
        var variables = Build();

        variables["appointmentDate"].Should().Be("07/03/2031");
        variables["appointmentTime"].Should().Be("09:05");
    }

    [Theory]
    [InlineData("ar-SA")]
    [InlineData("en-US")]
    [InlineData("fi-FI")]
    public void La_fecha_y_la_hora_no_dependen_de_la_cultura_del_servidor(string culture)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);

            var variables = Build();

            variables["appointmentDate"].Should().Be("07/03/2031");
            variables["appointmentTime"].Should().Be("09:05");
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Los_enlaces_llevan_cada_uno_su_token()
    {
        var variables = Build(confirm: "tok-confirmar", cancel: "tok-cancelar");

        variables["confirmUrl"].Should().Be("https://mtb.masquecitas.com/cita/enlace?token=tok-confirmar");
        variables["cancelUrl"].Should().Be("https://mtb.masquecitas.com/cita/enlace?token=tok-cancelar");
    }

    [Theory]
    [InlineData("https://mtb.masquecitas.com/")]
    [InlineData("https://mtb.masquecitas.com//")]
    public void Quita_las_barras_finales_de_la_URL_base(string baseUrl)
    {
        Build(baseUrl: baseUrl)["confirmUrl"].Should().Be("https://mtb.masquecitas.com/cita/enlace?token=c-1");
    }

    [Fact]
    public void Escapa_el_token_en_la_URL()
    {
        Build(confirm: "a+b/c=d e&f")["confirmUrl"]
            .Should().Be("https://mtb.masquecitas.com/cita/enlace?token=a%2Bb%2Fc%3Dd%20e%26f");
    }
}
