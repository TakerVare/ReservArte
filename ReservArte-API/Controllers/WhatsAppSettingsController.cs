using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReservArte.Application.DTOs.Organizations;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Shared.Api;

namespace ReservArte.API.Controllers;

/// <summary>
/// WhatsApp del centro (H-51, H-62, H-66): proveedor y credenciales. Solo un
/// Admin lo lee o cambia: el token de Meta es una credencial del centro y la
/// lectura, aunque no la devuelve, es configuración de gestión.
/// </summary>
[ApiController]
[Route("api/v1/organization/whatsapp")]
[Authorize(Roles = Roles.Admin)]
[ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
public class WhatsAppSettingsController : ApiControllerBase
{
    private readonly IWhatsAppSettingsService _whatsappSettings;
    private readonly IValidator<UpdateWhatsAppSettingsRequest> _updateValidator;

    public WhatsAppSettingsController(
        IWhatsAppSettingsService whatsappSettings,
        IValidator<UpdateWhatsAppSettingsRequest> updateValidator)
    {
        _whatsappSettings = whatsappSettings;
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
}
