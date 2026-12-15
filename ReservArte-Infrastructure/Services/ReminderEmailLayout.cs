using System.Net;
using System.Text;

namespace ReservArte.Infrastructure.Services;

/// <summary>
/// Genera el HTML del email de recordatorio con la estructura estándar.
/// </summary>
public static class ReminderEmailLayout
{
    private const string BrandColor = "#E91E63"; // Rosa de marca
    private const string TextColor = "#333333";  // Texto

    /// <summary>
    /// Renderiza el contenido del email de recordatorio con la estructura estándar:
    /// cabecera con el nombre del centro, párrafos, botones de confirmar y cancelar
    /// y la política de cancelación.
    /// </summary>
    public static string Render(string organizationName, string bodyText, string confirmUrl, string cancelUrl, int cancellationHoursThreshold)
    {
        var sb = new StringBuilder();

        // Codificamos todos los valores de entrada
        var encodedOrganizationName = WebUtility.HtmlEncode(organizationName);
        var encodedBodyText = WebUtility.HtmlEncode(bodyText);
        var encodedConfirmUrl = WebUtility.HtmlEncode(confirmUrl);
        var encodedCancelUrl = WebUtility.HtmlEncode(cancelUrl);

        // Comenzamos el documento HTML
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"es\">");
        sb.AppendLine("<head>");
        sb.AppendLine("    <meta charset=\"UTF-8\">");
        sb.AppendLine("    <meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">");
        sb.AppendLine("    <title>Recordatorio de cita</title>");
        sb.AppendLine("</head>");
        sb.AppendLine("<body style=\"margin: 0; padding: 0; font-family: Arial, sans-serif; background-color: #f5f5f5;\">");
        sb.AppendLine("    <table width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"background-color: #f5f5f5;\">");
        sb.AppendLine("        <tr>");
        sb.AppendLine("            <td align=\"center\">");
        sb.AppendLine("                <table width=\"600\" cellpadding=\"0\" cellspacing=\"0\" style=\"background-color: #ffffff; margin: 20px 0; border-radius: 8px; box-shadow: 0 2px 10px rgba(0,0,0,0.1); max-width: 600px;\">");

        // Cabecera con el nombre del centro
        sb.AppendLine("                    <tr>");
        sb.AppendLine("                        <td style=\"padding: 20px; background-color: " + BrandColor + "; color: white; text-align: center; border-radius: 8px 8px 0 0;\">");
        sb.AppendLine("                            <h1 style=\"margin: 0; font-size: 24px;\">Recordatorio de cita en " + encodedOrganizationName + "</h1>");
        sb.AppendLine("                        </td>");
        sb.AppendLine("                    </tr>");

        // Contenido principal
        sb.AppendLine("                    <tr>");
        sb.AppendLine("                        <td style=\"padding: 20px;\">");

        // Procesamos el texto del cuerpo separando párrafos por líneas en blanco y saltos de línea internos
        var paragraphs = encodedBodyText.Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var paragraph in paragraphs)
        {
            // Reemplazamos los saltos de línea simples dentro de cada párrafo por <br>
            var formattedParagraph = paragraph.Replace("\n", "<br>");
            sb.AppendLine("                            <p style=\"margin: 0 0 15px 0; color: " + TextColor + "; line-height: 1.5;\">" + formattedParagraph + "</p>");
        }

        // Botones de confirmar y cancelar
        sb.AppendLine("                            <table width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin: 20px 0;\">");
        sb.AppendLine("                                <tr>");
        sb.AppendLine("                                    <td align=\"center\">");
        sb.AppendLine("                                        <a href=\"" + encodedConfirmUrl + "\" style=\"display: inline-block; padding: 12px 24px; margin: 5px; background-color: " + BrandColor + "; color: white; text-decoration: none; border-radius: 4px; font-weight: bold;\">Confirmar asistencia</a>");
        sb.AppendLine("                                        <a href=\"" + encodedCancelUrl + "\" style=\"display: inline-block; padding: 12px 24px; margin: 5px; background-color: #f0f0f0; color: " + TextColor + "; text-decoration: none; border-radius: 4px; font-weight: bold;\">Cancelar cita</a>");
        sb.AppendLine("                                    </td>");
        sb.AppendLine("                                </tr>");
        sb.AppendLine("                            </table>");

        // Política de cancelación
        sb.AppendLine("                            <p style=\"margin: 20px 0 0 0; padding: 10px; background-color: #f9f9f9; border-left: 4px solid " + BrandColor + "; color: " + TextColor + "; font-size: 14px;\">");
        if (cancellationHoursThreshold == 0)
        {
            sb.AppendLine("                                Puedes cancelar en cualquier momento.");
        }
        else
        {
            sb.AppendLine("                                Si necesitas cancelar, hazlo con al menos " + cancellationHoursThreshold + " horas de antelación.");
        }
        sb.AppendLine("                            </p>");

        sb.AppendLine("                        </td>");
        sb.AppendLine("                    </tr>");

        // Pie del documento
        sb.AppendLine("                    <tr>");
        sb.AppendLine("                        <td style=\"padding: 20px; text-align: center; color: #999999; font-size: 12px; border-top: 1px solid #eee;\">");
        sb.AppendLine("                            &copy; " + DateTime.Now.Year + " ReservArte. Todos los derechos reservados.");
        sb.AppendLine("                        </td>");
        sb.AppendLine("                    </tr>");
        sb.AppendLine("                </table>");
        sb.AppendLine("            </td>");
        sb.AppendLine("        </tr>");
        sb.AppendLine("    </table>");
        sb.AppendLine("</body>");
        sb.AppendLine("</html>");

        return sb.ToString();
    }
}
