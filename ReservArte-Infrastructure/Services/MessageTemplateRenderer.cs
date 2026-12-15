using System.Net;
using System.Text.RegularExpressions;

namespace ReservArte.Infrastructure.Services;

/// <summary>
/// Sustituye las variables <c>{{clave}}</c> de una plantilla de mensaje. Función pura.
/// </summary>
public static partial class MessageTemplateRenderer
{
    /// <summary>
    /// Cada <c>{{clave}}</c> (se admiten espacios dentro de las llaves) se cambia por su valor;
    /// una clave ausente de <paramref name="values"/> queda como cadena vacía. Con
    /// <paramref name="htmlEncode"/> se codifican los valores, nunca el texto de la plantilla.
    /// </summary>
    public static string Render(string template, IReadOnlyDictionary<string, string> values, bool htmlEncode)
    {
        return Variable().Replace(template, match =>
        {
            if (!values.TryGetValue(match.Groups[1].Value, out var value))
            {
                return string.Empty;
            }

            return htmlEncode ? WebUtility.HtmlEncode(value) : value;
        });
    }

    [GeneratedRegex(@"\{\{\s*([^{}\s]+)\s*\}\}")]
    private static partial Regex Variable();
}
