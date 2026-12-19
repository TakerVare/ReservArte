using ReservArte.Application.Common;
using ReservArte.Application.DTOs.Account;
using ReservArte.Application.DTOs.Customers;

namespace ReservArte.Application.Interfaces;

/// <summary>
/// Casos de uso del perfil propio de la cuenta autenticada (1an3ckthc93):
/// leer y editar el nombre, apellidos y teléfono de la cuenta del token,
/// sincronizando en la misma transacción sus fichas de clienta y de empleada
/// con el mismo Id. El email de acceso no se cambia aquí. Desde 1an3ckthc95
/// la clienta gestiona también sus propios consentimientos.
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

    // ── Consentimientos propios (1an3ckthc95) ─────────────────────────────

    /// <summary>
    /// Lista los consentimientos de la ficha de clienta de la cuenta del token
    /// (la ficha tiene el mismo Id que el usuario): TODAS las finalidades de
    /// <c>CustomerConsentTypes</c> en su orden, también las nunca dadas
    /// (<c>isGranted: false</c> y fechas nulas), solo con los vigentes. La ficha
    /// de baja sigue viéndose. Sin ficha → 404 GEN_NOT_FOUND.
    /// </summary>
    Task<Result<IReadOnlyList<CustomerConsentDto>>> GetOwnConsentsAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Da o retira una finalidad del consentimiento propio, reutilizando la
    /// lógica de <c>ICustomerService.SetConsentAsync</c> (retirar
    /// <c>data_processing</c> da de baja la ficha, H-47, y la ficha sigue
    /// consultable). Devuelve la lista completa, en el mismo orden que
    /// <c>GetOwnConsentsAsync</c>. Finalidad desconocida → 400 <c>consentType</c>
    /// <c>UnknownConsent</c>; sin ficha → 404 GEN_NOT_FOUND.
    /// </summary>
    Task<Result<IReadOnlyList<CustomerConsentDto>>> SetOwnConsentAsync(
        string consentType, UpdateConsentRequest request,
        CancellationToken cancellationToken = default);

    // ── Supresión de datos (1an3ckthc96, H-71) ─────────────────────────────

    /// <summary>
    /// La cuenta del token solicita la supresión de sus datos (H-71): envía a la
    /// dirección de contacto del centro (<c>Organization.Email</c>) un email de
    /// texto en español que identifica a la persona (nombre, apellidos, email,
    /// Id de cuenta y si tiene ficha de clienta o de empleada) y recuerda el
    /// plazo legal de un mes. Nunca lleva datos de salud ni notas, y la API no
    /// borra ni da de baja nada: eso lo decide el centro. Sin email de contacto
    /// en el centro → 409 GEN_CONFLICT, sin enviar nada. Devuelve el momento
    /// UTC de la solicitud.
    /// </summary>
    Task<Result<AccountDeletionRequestResult>> RequestDataDeletionAsync(
        CancellationToken cancellationToken = default);
}
