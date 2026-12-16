using ReservArte.Application.Common;

namespace ReservArte.Application.Interfaces;

/// <summary>
/// Comprueba la conexión con Meta (H-51, H-62) de la configuración del centro:
/// llama a la Graph API con el número y el token guardados. Un centro que no
/// usa Meta —sin fila, otro proveedor o sin credenciales— devuelve
/// <c>not_configured</c> sin llamar a Meta; el token nunca sale en la respuesta.
/// </summary>
public interface IMetaStatusService
{
    /// <summary>
    /// Estado de la conexión: <c>connected</c> (con el número de pantalla que
    /// Meta devuelve), <c>invalid_credentials</c> si el token no se puede
    /// descifrar o Meta responde 400, 401 o 403, o <c>not_configured</c>. Meta
    /// caído o con otra respuesta falla con <c>ORG_WHATSAPP_UNAVAILABLE</c>.
    /// </summary>
    Task<Result<MetaStatusDto>> GetStatusAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Estado de la conexión del centro con Meta. <c>DisplayPhoneNumber</c> solo se
/// rellena en <c>connected</c>.
/// </summary>
public sealed record MetaStatusDto(string Status, string? DisplayPhoneNumber);
