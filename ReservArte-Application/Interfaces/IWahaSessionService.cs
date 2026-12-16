using ReservArte.Application.Common;

namespace ReservArte.Application.Interfaces;

/// <summary>
/// Sesión de WAHA del centro de la petición (H-51): arrancar la sesión en el
/// servidor, leer su estado normalizado y el QR de vinculación. Un centro sin
/// sesión de WAHA —sin fila de configuración, otro proveedor o sin sesión—
/// falla con <c>ORG_WHATSAPP_NOT_WAHA</c> sin llamar al servidor, y WAHA
/// caído o con error, con <c>ORG_WHATSAPP_UNAVAILABLE</c>.
/// </summary>
public interface IWahaSessionService
{
    /// <summary>Arranca la sesión del centro en el servidor de WAHA.</summary>
    Task<Result<WahaSessionStatusDto>> StartAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Estado normalizado de la sesión: <c>connected</c>, <c>waiting_qr</c>,
    /// <c>starting</c>, <c>disconnected</c> o <c>not_configured</c> cuando el
    /// servidor no conoce la sesión.
    /// </summary>
    Task<Result<WahaSessionStatusDto>> GetStatusAsync(CancellationToken cancellationToken = default);

    /// <summary>QR de la sesión en PNG, codificado en base64.</summary>
    Task<Result<WahaQrDto>> GetQrAsync(CancellationToken cancellationToken = default);
}

/// <summary>Estado normalizado de la sesión de WAHA del centro.</summary>
public sealed record WahaSessionStatusDto(string Status);

/// <summary>QR de la sesión de WAHA del centro: PNG codificado en base64.</summary>
public sealed record WahaQrDto(string QrPngBase64);
