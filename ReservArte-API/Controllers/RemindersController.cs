using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReservArte.Application.DTOs.Reminders;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Shared.Api;

namespace ReservArte.API.Controllers;

/// <summary>
/// Recordatorios del centro (RA-869d7f5wx). La configuración la leen solo
/// Admin y Manager: es de gestión del centro, no la necesita una clienta al
/// reservar. La lista trae activos e inactivos, por orden, con el nombre de su
/// plantilla.
/// </summary>
[ApiController]
[Route("api/v1/reminders")]
[Authorize(Roles = ManagementRoles)]
[ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
public class RemindersController : ApiControllerBase
{
    /// <summary>Gestión de los recordatorios.</summary>
    public const string ManagementRoles = Roles.Admin + "," + Roles.Manager;

    private readonly IReminderConfigurationService _configurationService;

    public RemindersController(IReminderConfigurationService configurationService)
    {
        _configurationService = configurationService;
    }

    /// <summary>
    /// Configuración completa de los recordatorios del centro, en el orden que
    /// fija el repositorio. Un centro sin recordatorios recibe la lista vacía.
    /// </summary>
    [HttpGet("configuration")]
    [ProducesResponseType(typeof(ApiResponse<ApiItems<ReminderConfigurationDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetConfiguration(CancellationToken cancellationToken)
    {
        var result = await _configurationService.GetAllAsync(cancellationToken);

        return result.Success
            ? Ok(ApiResponse.Ok(new ApiItems<ReminderConfigurationDto> { Items = result.Data! }, Meta))
            : FromFailure(result);
    }
}
