using System.Text.Json;
using AwesomeAssertions;
using ReservArte.Infrastructure.Services.WhatsApp;
using Xunit;

namespace ReservArte.UnitTests;

public class MetaPayloadsTests
{
    [Fact]
    public void El_cuerpo_lleva_la_plantilla_el_idioma_y_el_numero_sin_mas()
    {
        var body = MetaPayloads.TemplateBody("+34600123456", "recordatorio-cita", new[] { "María", "10:00" });

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        root.GetProperty("messaging_product").GetString().Should().Be("whatsapp");
        root.GetProperty("to").GetString().Should().Be("34600123456");
        root.GetProperty("type").GetString().Should().Be("template");
        root.GetProperty("template").GetProperty("name").GetString().Should().Be("recordatorio-cita");
        root.GetProperty("template").GetProperty("language").GetProperty("code").GetString()
            .Should().Be("es");
    }

    [Fact]
    public void Los_parametros_van_en_orden()
    {
        var body = MetaPayloads.TemplateBody(
            "+34600123456",
            "recordatorio-cita",
            new[] { "María", "mañana", "10:00" });

        using var document = JsonDocument.Parse(body);
        var parameters = document.RootElement.GetProperty("template")
            .GetProperty("components")[0].GetProperty("parameters");
        parameters.GetArrayLength().Should().Be(3);
        parameters[0].GetProperty("text").GetString().Should().Be("María");
        parameters[1].GetProperty("text").GetString().Should().Be("mañana");
        parameters[2].GetProperty("text").GetString().Should().Be("10:00");
    }

    [Fact]
    public void Sin_parametros_no_hay_componentes()
    {
        var body = MetaPayloads.TemplateBody("+34600123456", "codigo-reserva", Array.Empty<string>());

        using var document = JsonDocument.Parse(body);
        document.RootElement.GetProperty("template").GetProperty("components").GetArrayLength()
            .Should().Be(0);
    }

    [Fact]
    public void Lee_el_id_del_mensaje_y_el_mensaje_de_error()
    {
        MetaPayloads.MessageId("""{"messages":[{"id":"wamid.HBgLMTIzNA"}]}""")
            .Should().Be("wamid.HBgLMTIzNA");
        MetaPayloads.ErrorMessage("""{"error":{"message":"Plantilla no aprobada"}}""")
            .Should().Be("Plantilla no aprobada");
    }

    [Fact]
    public void Un_JSON_no_valido_da_null()
    {
        MetaPayloads.MessageId("no es JSON").Should().BeNull();
        MetaPayloads.ErrorMessage("no es JSON").Should().BeNull();
        MetaPayloads.MessageId("""{"error":{"message":"fallo"}}""").Should().BeNull();
        MetaPayloads.ErrorMessage("""{"messages":[{"id":"wamid.X"}]}""").Should().BeNull();
        MetaPayloads.MessageId("""{"messages":[]}""").Should().BeNull();
    }
}
