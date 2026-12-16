using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ReservArte.API.Extensions;
using ReservArte.Application.DTOs.Appointments;
using ReservArte.Application.Interfaces;
using ReservArte.Shared.Api;

namespace ReservArte.API.Controllers;

/// <summary>
/// Enlaces públicos del recordatorio (RA-869d7f61y, H-56): sin sesión, el centro
/// lo resuelve <c>TenantMiddleware</c> por cabecera o subdominio, como en el
/// resto de la API; un token de otro centro es inválido. La lógica y el
/// consumo del token viven en <see cref="IAppointmentLinkService"/>.
/// </summary>
[ApiController]
[Route("api/v1/appointment-links")]
[EnableRateLimiting(RateLimitingServiceExtensions.AppointmentLinksPolicy)]
public class AppointmentLinksController : ApiControllerBase
{
    private readonly IAppointmentLinkService _linkService;

    public AppointmentLinksController(IAppointmentLinkService linkService)
    {
        _linkService = linkService;
    }

    /// <summary>
    /// Datos de la cita del enlace para mostrarlos, sin escribir nada: los
    /// antivirus del correo abren los enlaces al recibirlo.
    /// </summary>
    [HttpGet("{token}")]
    [ProducesResponseType(typeof(ApiResponse<AppointmentLinkDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAsync(string token, CancellationToken cancellationToken)
    {
        var result = await _linkService.GetAsync(token, cancellationToken);

        return result.Success ? Ok(ApiResponse.Ok(result.Data!, Meta)) : FromFailure(result);
    }

    /// <summary>
    /// Ejecuta la acción del enlace (<c>confirm</c> o <c>cancel</c>) una sola
    /// vez y gasta el token.
    /// </summary>
    [HttpPost("{token}")]
    [ProducesResponseType(typeof(ApiResponse<AppointmentLinkDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExecuteAsync(string token, CancellationToken cancellationToken)
    {
        var result = await _linkService.ExecuteAsync(token, cancellationToken);

        return result.Success ? Ok(ApiResponse.Ok(result.Data!, Meta)) : FromFailure(result);
    }
}
