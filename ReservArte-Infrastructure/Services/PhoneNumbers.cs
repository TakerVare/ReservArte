using System.Text.RegularExpressions;

namespace ReservArte.Infrastructure.Services;

public static class PhoneNumbers
{
    public static string? ToE164(string? phone, string defaultCountryCode = "34")
    {
        if (string.IsNullOrWhiteSpace(phone))
            return null;

        // Remove all non-digit characters except +
        var digitsOnly = Regex.Replace(phone, @"[^\d+]", "");

        // If it starts with 00, replace with +
        if (digitsOnly.StartsWith("00"))
        {
            digitsOnly = "+" + digitsOnly.Substring(2);
        }

        // If it doesn't start with +, assume default country code
        if (!digitsOnly.StartsWith("+"))
        {
            digitsOnly = $"+{defaultCountryCode}{digitsOnly}";
        }

        // Remove leading +
        var phoneNumber = digitsOnly.Substring(1);

        // Check if the number of digits is between 8 and 15
        if (phoneNumber.Length < 8 || phoneNumber.Length > 15)
            return null;

        return digitsOnly;
    }
}
