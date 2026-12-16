using System.Text.Json;
using AwesomeAssertions;
using ReservArte.Infrastructure.Services.WhatsApp;
using Xunit;

namespace ReservArte.UnitTests;

public class WahaPayloadsTests
{
    [Theory]
    [InlineData("+34600123456", "34600123456@c.us")]
    [InlineData("+442079460958", "442079460958@c.us")]
    public void El_chatId_es_el_numero_sin_mas_y_con_c_us(string phone, string expected)
    {
        WahaPayloads.ChatId(phone).Should().Be(expected);
    }

    [Fact]
    public void El_cuerpo_lleva_sesion_chat_y_texto()
    {
        var body = WahaPayloads.SendTextBody("morethanbrows", "+34600123456", "Hola, tu cita es a las 10:00");

        using var document = JsonDocument.Parse(body);
        document.RootElement.GetProperty("session").GetString().Should().Be("morethanbrows");
        document.RootElement.GetProperty("chatId").GetString().Should().Be("34600123456@c.us");
        document.RootElement.GetProperty("text").GetString().Should().Be("Hola, tu cita es a las 10:00");
    }

    [Theory]
    [InlineData("""{"id":"ABC123"}""", "ABC123")]
    [InlineData("""{"id":{"_serialized":"ABC123"}}""", "ABC123")]
    public void Lee_el_id_como_cadena_o_como_serialized(string responseJson, string expected)
    {
        WahaPayloads.MessageId(responseJson).Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("no es JSON")]
    [InlineData("""{"estado":"enviado"}""")]
    [InlineData("""{"id":null}""")]
    [InlineData("""{"id":{"otra":"cosa"}}""")]
    [InlineData("[]")]
    [InlineData("\"ok\"")]
    [InlineData("123")]
    [InlineData("null")]
    public void Un_JSON_sin_id_o_no_valido_da_null(string responseJson)
    {
        WahaPayloads.MessageId(responseJson).Should().BeNull();
    }
}
