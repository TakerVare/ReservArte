using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReservArte.Application.DTOs.Reminders;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Shared.Api;

namespace ReservArte.API.Controllers;

/// <summary>
/// Recordatorios del centro (RA-869d7f5wx). La configuración la gestionan solo
/// Admin y Manager: es de gestión del centro, no la necesita una clienta al
/// reservar. La lista trae activos e inactivos, por orden, con el nombre de su
/// plantilla, y la edición cambia antelación, canal, estado y franja.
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
    private readonly IValidator<UpdateReminderConfigurationRequest> _updateValidator;

    public RemindersController(
        IReminderConfigurationService configurationService,
        IValidator<UpdateReminderConfigurationRequest> updateValidator)
    {
        _configurationService = configurationService;
        _updateValidator = updateValidator;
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

    /// <summary>
    /// Edita un recordatorio del centro: antelación, canal, si está activo y
    /// franja de envío. No cambia el orden ni la plantilla. Un recordatorio
    /// inexistente o de otro centro da 404; una franja incompleta o una
    /// antelación fuera de rango, 400 por campo.
    /// </summary>
    [HttpPut("configuration/{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<ReminderConfigurationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        int id, UpdateReminderConfigurationRequest request, CancellationToken cancellationToken)
    {
        var invalid = await ValidateAsync(_updateValidator, request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var result = await _configurationService.UpdateAsync(id, request, cancellationToken);

        return result.Success ? Ok(ApiResponse.Ok(result.Data!, Meta)) : FromFailure(result);
    }

    /// <summary>
    /// Historial de avisos del centro (`1an3cktg5xb`): qué avisos salieron, cuáles
    /// fallaron y por qué. Paginado, filtrado por estado, canal y rango de creación
    /// (UTC con zona obligatoria; `both` no vale, cada aviso es de un canal), del más
    /// reciente al más antiguo. La hora de la cita sale en UTC, convertida desde la
    /// hora local del centro.
    /// </summary>
    [HttpGet("logs")]
    [ProducesResponseType(typeof(ApiResponse<ApiItems<ReminderLogDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetLogs(
        [FromQuery] string? status,
        [FromQuery] string? channel,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _configurationService.GetLogsAsync(
            status, channel, from, to, page, pageSize, cancellationToken);
        if (!result.Success)
        {
            return FromFailure(result);
        }

        var paged = result.Data!;
        var pagination = new ApiPagination
        {
            Page = paged.Page,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            TotalPages = paged.TotalPages,
        };

        return Ok(ApiResponse.Ok(
            new ApiItems<ReminderLogDto> { Items = paged.Items },
            ApiMeta.Create(HttpContext.TraceIdentifier, pagination)));
    }
}
