using ReservArte.Application.Common;
using ReservArte.Application.DTOs.Organizations;

namespace ReservArte.Application.Interfaces;

/// <summary>
/// Configuración de WhatsApp del centro de la petición (H-51, H-62, H-66). Un
/// centro sin configuración guardada responde con el proveedor
/// <c>none</c>: leer no crea la fila y el token de Meta nunca se devuelve,
/// solo si hay uno guardado.
/// </summary>
public interface IWhatsAppSettingsService
{
    Task<Result<WhatsAppSettingsDto>> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Reemplaza la configuración (crea la fila si no existe).</summary>
    Task<Result<WhatsAppSettingsDto>> UpdateAsync(
        UpdateWhatsAppSettingsRequest request, CancellationToken cancellationToken = default);
}
