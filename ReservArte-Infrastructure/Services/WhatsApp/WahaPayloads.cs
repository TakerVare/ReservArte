using System.Text.Json;

namespace ReservArte.Infrastructure.Services.WhatsApp;

/// <summary>
/// Construcción y lectura de los cuerpos de la API de WAHA como funciones puras, para que el
/// cliente HTTP solo tenga que enviarlos.
/// </summary>
public static class WahaPayloads
{
    /// <summary>Convierte un teléfono E.164 (+34600123456) en el chatId de WhatsApp (34600123456@c.us).</summary>
    public static string ChatId(string phoneE164)
    {
        return phoneE164.TrimStart('+') + "@c.us";
    }

    /// <summary>Cuerpo JSON de <c>POST /api/sendText</c> de WAHA.</summary>
    public static string SendTextBody(string session, string phoneE164, string text)
    {
        var payload = new { session, chatId = ChatId(phoneE164), text };
        return JsonSerializer.Serialize(payload);
    }

    /// <summary>
    /// Extrae el <c>id</c> de la respuesta de WAHA: directamente si es una cadena, o
    /// <c>id._serialized</c> si es un objeto. Devuelve <c>null</c> si no está o el JSON no es válido.
    /// </summary>
    public static string? MessageId(string responseJson)
    {
        try
        {
            using var document = JsonDocument.Parse(responseJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("id", out var id))
            {
                return null;
            }

            return id.ValueKind switch
            {
                JsonValueKind.String => id.GetString(),
                JsonValueKind.Object when id.TryGetProperty("_serialized", out var serialized)
                    && serialized.ValueKind == JsonValueKind.String => serialized.GetString(),
                _ => null,
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
