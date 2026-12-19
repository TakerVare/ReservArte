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
}
