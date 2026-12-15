using System.Text.RegularExpressions;

namespace ReservArte.Infrastructure.Services;

/// <summary>Teléfonos en formato internacional E.164 (+ y de 8 a 15 dígitos), para WhatsApp.</summary>
public static partial class PhoneNumbers
{
    /// <summary>
    /// Quita espacios, guiones, puntos y paréntesis; «00» inicial pasa a «+»; un número sin prefijo
    /// de 9 dígitos recibe el prefijo del país por defecto. Cualquier otra cosa (letras, un «+» que no
    /// va al principio, un número local de otra longitud) devuelve <c>null</c>.
    /// </summary>
    public static string? ToE164(string? phone, string defaultCountryCode = "34")
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return null;
        }

        var limpio = Separadores().Replace(phone, "");
        if (limpio.StartsWith("00", StringComparison.Ordinal))
        {
            limpio = "+" + limpio[2..];
        }
        else if (!limpio.StartsWith('+'))
        {
            if (!SoloDigitos().IsMatch(limpio) || limpio.Length != 9)
            {
                return null;
            }
            limpio = $"+{defaultCountryCode}{limpio}";
        }

        return E164().IsMatch(limpio) ? limpio : null;
    }

    [GeneratedRegex(@"[\s\-.()]")]
    private static partial Regex Separadores();

    [GeneratedRegex(@"^\d+$")]
    private static partial Regex SoloDigitos();

    [GeneratedRegex(@"^\+\d{8,15}$")]
    private static partial Regex E164();
}
