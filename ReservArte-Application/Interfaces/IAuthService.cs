using ReservArte.Application.Common;
using ReservArte.Application.DTOs.Auth;

namespace ReservArte.Application.Interfaces;

/// <summary>
/// Flujos de autenticación local (vol. 1 §4.4.1): login, registro,
/// renovación con rotación de refresh token y recuperación de contraseña.
/// La organización llega resuelta por el TenantMiddleware.
/// </summary>
public interface IAuthService
{
    Task<Result<AuthResponse>> LoginAsync(LoginRequest request, Guid organizationId, string? ipAddress);

    Task<Result<AuthResponse>> RegisterAsync(RegisterRequest request, Guid organizationId, string? ipAddress);

    Task<Result<AuthResponse>> RefreshTokenAsync(string refreshToken, string? ipAddress);

    /// <summary>
    /// Revoca el refresh token dado (logout, 1an3cktg5zf): solo si existe y no
    /// está ya revocado. Los demás tokens del mismo usuario siguen vivos —
    /// cerrar sesión en un dispositivo no cierra las demás sesiones—. Si el
    /// token es desconocido, ya revocado o caducado, termina igualmente: el
    /// endpoint es idempotente y no diferencia entre esos casos.
    /// </summary>
    Task RevokeRefreshTokenAsync(string refreshToken, string? ipAddress);

    /// <summary>
    /// Canjea el ticket intermedio de 2FA (mfa_pending) + el código (TOTP o
    /// de recuperación) por el par de tokens definitivo. Vol. 1 §4.4.2.
    /// </summary>
    Task<Result<AuthResponse>> VerifyMfaAsync(
        string mfaTicket, string code, Guid organizationId, string? ipAddress);

    /// <summary>
    /// Login social tras el callback del IdP (vol. 1 §4.4.1): localiza al
    /// usuario por su vínculo en AspNetUserLogins; si no existe, vincula por
    /// email a un usuario existente de la organización; y si tampoco, crea
    /// una cuenta solo-social (sin contraseña local).
    /// </summary>
    Task<Result<AuthResponse>> ExternalLoginAsync(
        string provider,
        string providerKey,
        string? email,
        string? firstName,
        string? lastName,
        Guid organizationId,
        string? ipAddress);

    /// <summary>Siempre completa sin revelar si el email existe (anti-enumeración).</summary>
    Task ForgotPasswordAsync(string email, Guid organizationId);

    /// <summary>
    /// Restablece la contraseña con el token recibido por email. Valida el
    /// token contra Identity; si es válido y el usuario pertenece a la
    /// organización, cambia la contraseña. Vol. 1 §4.4.1.
    /// </summary>
    Task<Result<object>> ResetPasswordAsync(ResetPasswordRequest request, Guid organizationId);

    /// <summary>
    /// Establece la contraseña desde una invitación de alta (RA-869f17y68).
    /// Valida el token contra el proveedor «Invitation» (7 días) y solo admite
    /// cuentas que aún no tienen contraseña. Respuesta opaca en cualquier fallo
    /// del enlace, igual que el restablecimiento.
    /// </summary>
    Task<Result<object>> SetPasswordAsync(SetPasswordRequest request, Guid organizationId);
}
