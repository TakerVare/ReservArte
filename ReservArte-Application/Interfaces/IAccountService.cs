using ReservArte.Application.Common;
using ReservArte.Application.DTOs.Account;

namespace ReservArte.Application.Interfaces;

/// <summary>
/// Casos de uso del perfil propio de la cuenta autenticada (1an3ckthc93):
/// leer y editar el nombre, apellidos y teléfono de la cuenta del token,
/// sincronizando en la misma transacción sus fichas de clienta y de empleada
/// con el mismo Id. El email de acceso no se cambia aquí.
/// </summary>
public interface IAccountService
{
    /// <summary>
    /// Perfil de la cuenta del token: datos, rol, 2FA, si tiene contraseña y
    /// si tiene ficha de clienta en el centro. Sin usuario para el `sub` del
    /// token → AUTH_INVALID_CREDENTIALS.
    /// </summary>
    Task<Result<AccountProfileDto>> GetOwnProfileAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Edita nombre, apellidos y teléfono de la cuenta del token, normalizando
    /// el teléfono a E.164 (vacío o solo espacios → null) y sincronizando la
    /// ficha de clienta y la de empleada con el mismo Id, si existen. Todo en
    /// una transacción (RA-869f1811u). Devuelve el perfil resultante.
    /// </summary>
    Task<Result<AccountProfileDto>> UpdateOwnProfileAsync(
        UpdateAccountProfileRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cambia la contraseña de la cuenta del token (1an3ckthc94). Comprueba la
    /// actual (400 <c>currentPassword</c> si no es, NUNCA 401: la SPA cerraría
    /// la sesión), aplica la política de Identity a la nueva (400
    /// <c>newPassword</c>) y, si la cuenta solo entra con un proveedor social,
    /// responde 409 AUTH_PASSWORD_NOT_SET. Con éxito, en una transacción:
    /// <c>UserManager.ChangePasswordAsync</c> (renueva el sello de seguridad),
    /// revoca TODOS los refresh tokens vigentes de la cuenta (la cookie
    /// <c>ra_refresh</c> no llega a este endpoint, así que no se puede
    /// distinguir el de este dispositivo) y crea uno nuevo para este equipo.
    /// Devuelve el token y su caducidad para que el controlador los fije en la
    /// cookie; el token nunca va en el JSON.
    /// </summary>
    Task<Result<PasswordChangeResult>> ChangeOwnPasswordAsync(
        ChangeAccountPasswordRequest request, string? ipAddress,
        CancellationToken cancellationToken = default);
}
