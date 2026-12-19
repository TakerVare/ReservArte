namespace ReservArte.Application.DTOs.Account;

/// <summary>
/// Resultado interno del cambio de contraseña con éxito (1an3ckthc94): el
/// refresh token nuevo de este dispositivo y su caducidad. El token NUNCA va
/// en el JSON de la respuesta: el controlador lo fija en la cookie
/// <c>ra_refresh</c> y el cuerpo solo lleva <c>{ changed: true }</c>.
/// </summary>
public class PasswordChangeResult
{
    public string RefreshToken { get; init; } = string.Empty;

    public DateTime RefreshTokenExpiresAt { get; init; }
}
