using System.Text.Json.Serialization;

namespace ReservArte.Application.DTOs.Auth;

/// <summary>
/// Respuesta de un login/registro. En el caso normal trae el access token y
/// el usuario; el refresh token solo viaja en la cookie httpOnly que el
/// controlador fija (H-64, 1an3cktg5zk). Si la cuenta tiene 2FA activo, en su
/// lugar viaja MfaRequired = true + MfaTicket (canjeable en /auth/mfa/verify);
/// los campos de token quedan vacíos hasta superar el segundo factor.
/// </summary>
public class AuthResponse
{
    public string AccessToken { get; set; } = string.Empty;

    /// <summary>
    /// Solo interno (1an3cktg5zk): la API lo escribe en la cookie httpOnly
    /// <c>ra_refresh</c>; ya no entra en el contrato JSON.
    /// </summary>
    [JsonIgnore]
    public string RefreshToken { get; set; } = string.Empty;

    /// <summary>
    /// Caducidad (UTC) del refresh token, igual a la guardada en la base. Solo
    /// interna: la API la usa para fijar la cookie httpOnly (H-64) y no entra
    /// en el contrato JSON.
    /// </summary>
    [JsonIgnore]
    public DateTime RefreshTokenExpiresAt { get; set; }

    public UserDto? User { get; set; }

    public bool MfaRequired { get; set; }

    public string? MfaTicket { get; set; }
}

/// <summary>Datos públicos del usuario autenticado (nunca incluye hash ni secretos).</summary>
public class UserDto
{
    public int Id { get; set; }

    public string Email { get; set; } = string.Empty;

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string Rol { get; set; } = string.Empty;
}
