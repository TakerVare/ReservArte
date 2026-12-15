using System.Net;
using AwesomeAssertions;
using ReservArte.Infrastructure.Services;
using Xunit;

namespace ReservArte.UnitTests;

/// <summary>
/// Sustitución de las variables <c>{{nombre}}</c> de una plantilla de mensaje.
/// </summary>
public class MessageTemplateRendererTests
{
    [Fact]
    public void Sustituye_las_variables_conocidas()
    {
        var values = new Dictionary<string, string>
        {
            ["customerName"] = "Ana",
            ["time"] = "10:30",
        };

        var result = MessageTemplateRenderer.Render("Hola {{customerName}}, te esperamos a las {{time}}.", values, htmlEncode: false);

        result.Should().Be("Hola Ana, te esperamos a las 10:30.");
    }

    [Fact]
    public void Admite_espacios_dentro_de_las_llaves()
    {
        var values = new Dictionary<string, string> { ["customerName"] = "Ana" };

        var result = MessageTemplateRenderer.Render("Hola {{ customerName }} y {{  customerName}}", values, htmlEncode: false);

        result.Should().Be("Hola Ana y Ana");
    }

    [Fact]
    public void Una_variable_desconocida_queda_vacia()
    {
        var values = new Dictionary<string, string> { ["customerName"] = "Ana" };

        var result = MessageTemplateRenderer.Render("Hola {{customerName}}{{otra}}!", values, htmlEncode: false);

        result.Should().Be("Hola Ana!");
    }

    [Fact]
    public void Con_htmlEncode_codifica_los_valores_pero_no_la_plantilla()
    {
        var values = new Dictionary<string, string> { ["nombre"] = "<b>Ana & Eva</b>" };

        var result = MessageTemplateRenderer.Render("<p>{{nombre}}</p>", values, htmlEncode: true);

        result.Should().Be("<p>" + WebUtility.HtmlEncode("<b>Ana & Eva</b>") + "</p>");
        result.Should().StartWith("<p>").And.EndWith("</p>");
    }
}
