using System.Text.Json;

namespace ReservArte.Infrastructure.Services.WhatsApp;

/// <summary>
/// Construcción y lectura de los cuerpos de la Cloud API de Meta como funciones puras, para que el
/// cliente HTTP solo tenga que enviarlos.
/// </summary>
public static class MetaPayloads
{
    /// <summary>Cuerpo JSON de la Cloud API de Meta para enviar una plantilla de WhatsApp.</summary>
    public static string TemplateBody(
        string phoneE164,
        string templateName,
        IReadOnlyList<string> parameters,
        string languageCode = "es")
    {
        object[] components = parameters.Count == 0
            ? Array.Empty<object>()
            : new object[]
            {
                new
                {
                    type = "body",
                    parameters = parameters.Select(p => new { type = "text", text = p }).ToArray()
                }
            };

        var payload = new
        {
            messaging_product = "whatsapp",
            to = phoneE164.TrimStart('+'),
            type = "template",
            template = new
            {
                name = templateName,
                language = new { code = languageCode },
                components
            }
        };
        return JsonSerializer.Serialize(payload);
    }

    /// <summary>
    /// Extrae el <c>id</c> del primer mensaje de la respuesta de Meta (<c>messages[0].id</c>).
    /// Devuelve <c>null</c> si no está o el JSON no es válido.
    /// </summary>
    public static string? MessageId(string responseJson)
    {
        try
        {
            using var document = JsonDocument.Parse(responseJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("messages", out var messages)
                || messages.ValueKind != JsonValueKind.Array
                || messages.GetArrayLength() == 0
                || !messages[0].TryGetProperty("id", out var id)
                || id.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            return id.GetString();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Extrae el <c>message</c> del error de la respuesta de Meta (<c>error.message</c>).
    /// Devuelve <c>null</c> si no está o el JSON no es válido.
    /// </summary>
    public static string? ErrorMessage(string responseJson)
    {
        try
        {
            using var document = JsonDocument.Parse(responseJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("error", out var error)
                || error.ValueKind != JsonValueKind.Object
                || !error.TryGetProperty("message", out var message)
                || message.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            return message.GetString();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
