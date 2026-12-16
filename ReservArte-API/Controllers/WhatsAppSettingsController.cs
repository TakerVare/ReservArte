using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReservArte.Application.DTOs.Organizations;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Shared.Api;

namespace ReservArte.API.Controllers;

/// <summary>
/// WhatsApp del centro (H-51, H-62, H-66): proveedor, credenciales y sesión
/// de WAHA. Solo un Admin lo lee o cambia: el token de Meta es una credencial
/// del centro y la lectura, aunque no la devuelve, es configuración de gestión.
/// </summary>
[ApiController]
[Route("api/v1/organization/whatsapp")]
[Authorize(Roles = Roles.Admin)]
[ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
public class WhatsAppSettingsController : ApiControllerBase
{
    private readonly IWhatsAppSettingsService _whatsappSettings;
    private readonly IWahaSessionService _wahaSession;
    private readonly IValidator<UpdateWhatsAppSettingsRequest> _updateValidator;

    public WhatsAppSettingsController(
        IWhatsAppSettingsService whatsappSettings,
        IWahaSessionService wahaSession,
        IValidator<UpdateWhatsAppSettingsRequest> updateValidator)
    {
        _whatsappSettings = whatsappSettings;
        _wahaSession = wahaSession;
        _updateValidator = updateValidator;
    }

    /// <summary>
    /// Configuración guardada. Un centro que aún no la ha guardado recibe el
    /// proveedor <c>none</c>, valores nulos y <c>metaTokenConfigured: false</c>;
    /// leer no crea la fila y el token de Meta nunca se devuelve.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<WhatsAppSettingsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await _whatsappSettings.GetAsync(cancellationToken);

        return result.Success ? Ok(ApiResponse.Ok(result.Data!, Meta)) : FromFailure(result);
    }

    /// <summary>
    /// Reemplaza la configuración: el proveedor y, según él, sus datos. Pasar a
    /// Meta sin token guardado exige <c>metaAccessToken</c> (un token vacío
    /// conserva el guardado); pasar a WAHA exige <c>acceptWahaRisk</c>.
    /// </summary>
    [HttpPut]
    [ProducesResponseType(typeof(ApiResponse<WhatsAppSettingsDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(
        UpdateWhatsAppSettingsRequest request, CancellationToken cancellationToken)
    {
        var invalid = await ValidateAsync(_updateValidator, request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var result = await _whatsappSettings.UpdateAsync(request, cancellationToken);

        return result.Success ? Ok(ApiResponse.Ok(result.Data!, Meta)) : FromFailure(result);
    }

    /// <summary>
    /// Arranca la sesión de WAHA del centro en el servidor (H-51) y devuelve
    /// su estado normalizado. El centro debe usar WAHA, si no 409
    /// <c>ORG_WHATSAPP_NOT_WAHA</c> sin llamar al servidor, y WAHA caído o
    /// con error, 502 <c>ORG_WHATSAPP_UNAVAILABLE</c>.
    /// </summary>
    [HttpPost("waha/start")]
    [ProducesResponseType(typeof(ApiResponse<WahaSessionStatusDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> StartWahaSession(CancellationToken cancellationToken)
    {
        var result = await _wahaSession.StartAsync(cancellationToken);

        return result.Success ? Ok(ApiResponse.Ok(result.Data!, Meta)) : FromFailure(result);
    }

    /// <summary>
    /// Estado normalizado de la sesión de WAHA del centro (H-51):
    /// <c>connected</c>, <c>waiting_qr</c>, <c>starting</c>, <c>disconnected</c>
    /// o <c>not_configured</c> cuando el servidor no conoce la sesión. Mismos
    /// 409 y 502 que el arranque.
    /// </summary>
    [HttpGet("waha/status")]
    [ProducesResponseType(typeof(ApiResponse<WahaSessionStatusDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> GetWahaStatus(CancellationToken cancellationToken)
    {
        var result = await _wahaSession.GetStatusAsync(cancellationToken);

        return result.Success ? Ok(ApiResponse.Ok(result.Data!, Meta)) : FromFailure(result);
    }

    /// <summary>
    /// QR de la sesión de WAHA del centro en PNG codificado en base64 (H-51),
    /// para vincular el número desde el móvil. Mismos 409 y 502 que el
    /// arranque.
    /// </summary>
    [HttpGet("waha/qr")]
    [ProducesResponseType(typeof(ApiResponse<WahaQrDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> GetWahaQr(CancellationToken cancellationToken)
    {
        var result = await _wahaSession.GetQrAsync(cancellationToken);

        return result.Success ? Ok(ApiResponse.Ok(result.Data!, Meta)) : FromFailure(result);
    }
}
