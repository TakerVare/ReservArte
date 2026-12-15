using System.Net;
using System.Text;

namespace ReservArte.Infrastructure.Services;

/// <summary>
/// HTML del email de recordatorio (H-65): cabecera con el nombre del centro, el texto de la plantilla,
/// los botones de confirmar y cancelar y la línea de la política de cancelación. Función pura.
/// </summary>
public static class ReminderEmailLayout
{
    // Colores de Documentation/Desing/styles-reference.html. Pasarán a ser por organización con la
    // identidad de marca (869f74u8c). El texto del botón va en negro: blanco sobre el rosa no contrasta.
    private const string RosaPrincipal = "#FFB6C1";   // --rosa-principal
    private const string RosaSecundario = "#FFE4E1";  // --rosa-secundario
    private const string Negro = "#1A1A1A";           // --negro
    private const string Blanco = "#FFFFFF";          // --blanco
    private const string GrisClaro = "#F5F5F5";       // --gris-claro
    private const string GrisMedio = "#E0E0E0";       // --gris-medio

    public static string Render(string organizationName, string bodyText, string confirmUrl, string cancelUrl,
        int cancellationHoursThreshold)
    {
        var centro = WebUtility.HtmlEncode(organizationName);
        var confirmar = WebUtility.HtmlEncode(confirmUrl);
        var cancelar = WebUtility.HtmlEncode(cancelUrl);
        var politica = cancellationHoursThreshold == 0
            ? "Puedes cancelar en cualquier momento."
            : $"Si necesitas cancelar, hazlo con al menos {cancellationHoursThreshold} horas de antelación.";

        var html = new StringBuilder();
        html.Append("<!DOCTYPE html><html lang=\"es\"><head><meta charset=\"UTF-8\">")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">")
            .Append("<title>Recordatorio de cita</title></head>")
            .Append($"<body style=\"margin:0;padding:0;background-color:{GrisClaro};font-family:Arial,Helvetica,sans-serif;color:{Negro};\">")
            .Append($"<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"background-color:{GrisClaro};\"><tr><td align=\"center\" style=\"padding:24px 8px;\">")
            .Append($"<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"max-width:600px;background-color:{Blanco};border:1px solid {GrisMedio};\">")
            .Append($"<tr><td style=\"padding:24px;background-color:{RosaSecundario};\">")
            .Append($"<h1 style=\"margin:0;font-size:22px;color:{Negro};\">{centro}</h1></td></tr>")
            .Append("<tr><td style=\"padding:24px;\">");

        foreach (var parrafo in Parrafos(bodyText))
        {
            html.Append($"<p style=\"margin:0 0 16px;line-height:1.5;\">{parrafo}</p>");
        }

        html.Append("<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:8px 0 24px;\"><tr>")
            .Append($"<td style=\"padding:0 8px 8px 0;\"><a href=\"{confirmar}\" style=\"display:inline-block;padding:12px 24px;background-color:{RosaPrincipal};color:{Negro};text-decoration:none;font-weight:bold;\">Confirmar asistencia</a></td>")
            .Append($"<td style=\"padding:0 0 8px;\"><a href=\"{cancelar}\" style=\"display:inline-block;padding:12px 24px;background-color:{Blanco};color:{Negro};border:1px solid {Negro};text-decoration:none;font-weight:bold;\">Cancelar cita</a></td>")
            .Append("</tr></table>")
            .Append($"<p style=\"margin:0;padding:12px;background-color:{GrisClaro};border-left:4px solid {RosaPrincipal};font-size:14px;\">{politica}</p>")
            .Append("</td></tr></table></td></tr></table></body></html>");

        return html.ToString();
    }

    /// <summary>Cada bloque separado por una línea en blanco es un párrafo; un salto simple, un &lt;br&gt;.</summary>
    private static IEnumerable<string> Parrafos(string bodyText) =>
        bodyText.Replace("\r\n", "\n").Replace('\r', '\n')
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(bloque => string.Join("<br>", bloque.Split('\n').Select(WebUtility.HtmlEncode)));
}
