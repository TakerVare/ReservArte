using System.Security.Cryptography;
using ReservArte.Domain.Entities;

namespace ReservArte.Infrastructure.Services;

/// <summary>
/// Genera tokens de un solo uso para confirmar o cancelar citas (RA-869d7f61y).
/// </summary>
public static class ConfirmationTokenFactory
{
    /// <summary>
    /// Crea un token de confirmación o cancelación.
    /// </summary>
    /// <param name="appointmentId">ID de la cita a confirmar o cancelar.</param>
    /// <param name="action">Acción del token: "confirm" o "cancel".</param>
    /// <param name="nowUtc">Instante actual en UTC.</param>
    /// <returns>Tupla con la entidad y el token en claro para enviar al usuario.</returns>
    public static (ConfirmationToken Entity, string PlainToken) Create(int appointmentId, string action, DateTime nowUtc)
    {
        if (!ConfirmationTokenActions.All.Contains(action))
            throw new ArgumentException($"Acción no válida: {action}. Debe ser una de: {string.Join(", ", ConfirmationTokenActions.All)}", nameof(action));

        // Generar token aleatorio de 32 bytes
        byte[] tokenBytes = new byte[32];
        RandomNumberGenerator.Fill(tokenBytes);

        // Convertir a base64url sin relleno (43 caracteres)
        string plainToken = Base64UrlEncode(tokenBytes);

        // Guardar el hash SHA-256 del token
        string tokenHash = Hash(plainToken);

        var tokenEntity = new ConfirmationToken
        {
            Token = tokenHash,
            AppointmentId = appointmentId,
            Action = action,
            ExpiresAt = nowUtc.AddHours(48),
            CreatedAt = nowUtc
        };

        return (tokenEntity, plainToken);
    }

    /// <summary>
    /// Calcula el hash SHA-256 del token en hexadecimal.
    /// </summary>
    /// <param name="plainToken">Token en claro.</param>
    /// <returns>Hash SHA-256 en hexadecimal minúsculas (64 caracteres).</returns>
    public static string Hash(string plainToken)
    {
        using var sha256 = SHA256.Create();
        byte[] tokenBytes = Base64UrlDecode(plainToken);
        byte[] hashBytes = sha256.ComputeHash(tokenBytes);
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    private static string Base64UrlEncode(byte[] input)
    {
        string base64 = Convert.ToBase64String(input);
        return base64.Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    private static byte[] Base64UrlDecode(string input)
    {
        string base64 = input.Replace('-', '+').Replace('_', '/');
        switch (base64.Length % 4)
        {
            case 2: base64 += "=="; break;
            case 3: base64 += "="; break;
        }
        return Convert.FromBase64String(base64);
    }
}
