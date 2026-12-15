using System.Text.RegularExpressions;
using AwesomeAssertions;
using ReservArte.Infrastructure.Services;
using Xunit;

namespace ReservArte.UnitTests;

public class ReminderEmailLayoutTests
{
    private static string Render(string bodyText = "Texto", string organizationName = "Centro",
        string confirmUrl = "https://c.test/confirmar", string cancelUrl = "https://c.test/cancelar", int hours = 24) =>
        ReminderEmailLayout.Render(organizationName, bodyText, confirmUrl, cancelUrl, hours);

    private static List<string> Parrafos(string html) =>
        Regex.Matches(html, "<p style=\"margin:0 0 16px;[^\"]*\">(.*?)</p>").Select(m => m.Groups[1].Value).ToList();

    [Fact]
    public void Separa_los_parrafos_y_los_saltos_de_linea()
    {
        var html = Render("Primer parrafo\n\nSegundo parrafo\nCon salto interno\n\nTercer parrafo");

        Parrafos(html).Should().Equal("Primer parrafo", "Segundo parrafo<br>Con salto interno", "Tercer parrafo");
    }

    [Fact]
    public void Los_saltos_de_linea_de_Windows_separan_igual()
    {
        var html = Render("Uno\r\n\r\nDos\r\nTres");

        Parrafos(html).Should().Equal("Uno", "Dos<br>Tres");
        html.Should().NotContain("\r");
    }

    [Fact]
    public void Codifica_el_texto_y_el_nombre_del_centro()
    {
        var html = Render("Hola <script>alert('x')</script>", "Centro <b>&</b>");

        html.Should().NotContain("<script>").And.NotContain("<b>");
        Parrafos(html).Should().Equal("Hola &lt;script&gt;alert(&#39;x&#39;)&lt;/script&gt;");
        html.Should().Contain(">Centro &lt;b&gt;&amp;&lt;/b&gt;</h1>");
    }

    [Fact]
    public void Lleva_los_dos_enlaces_con_sus_URL()
    {
        var html = Render(confirmUrl: "https://c.test/c?t=a&x=\"1\"", cancelUrl: "https://c.test/k?t=b");

        html.Should().Contain("<a href=\"https://c.test/c?t=a&amp;x=&quot;1&quot;\"");
        html.Should().Contain("<a href=\"https://c.test/k?t=b\"");
        html.Should().Contain(">Confirmar asistencia</a>").And.Contain(">Cancelar cita</a>");
    }

    [Fact]
    public void La_politica_dice_las_horas_del_centro()
    {
        Render(hours: 48).Should().Contain("Si necesitas cancelar, hazlo con al menos 48 horas de antelación.");
    }

    [Fact]
    public void Con_umbral_cero_se_puede_cancelar_siempre()
    {
        var html = Render(hours: 0);

        html.Should().Contain("Puedes cancelar en cualquier momento.");
        html.Should().NotContain("horas de antelación");
    }

    [Fact]
    public void Es_un_documento_completo_en_espanol_de_600_px_como_maximo()
    {
        var html = Render();

        html.Should().StartWith("<!DOCTYPE html><html lang=\"es\">").And.EndWith("</html>");
        html.Should().Contain("max-width:600px");
    }
}
