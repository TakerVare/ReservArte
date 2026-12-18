using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReservArte.Application.DTOs.Account;
using ReservArte.Application.Interfaces;
using ReservArte.Shared.Api;

namespace ReservArte.API.Controllers;

[ApiController]
[Route("api/v1/account")]
[Authorize]
public class AccountController : ApiControllerBase
{
    private readonly IAccountService _accountService;
    private readonly IValidator<UpdateAccountProfileRequest> _updateProfileValidator;

    public AccountController(
        IAccountService accountService,
        IValidator<UpdateAccountProfileRequest> updateProfileValidator)
    {
        _accountService = accountService;
        _updateProfileValidator = updateProfileValidator;
    }

    /// <summary>
    /// Datos del usuario autenticado, leídos de los claims del JWT. Primer
    /// endpoint protegido del proyecto: valida de punta a punta el esquema
    /// JwtBearer. Los endpoints MFA se añaden en las siguientes fases.
    /// </summary>
    [HttpGet("me")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public IActionResult Me()
    {
        var data = new
        {
            id = User.FindFirstValue("sub"),
            email = User.FindFirstValue("email"),
            role = User.FindFirstValue("role"),
            organizationId = User.FindFirstValue("organization_id"),
        };

        return Ok(ApiResponse.Ok<object>(data, Meta));
    }

    /// <summary>
    /// Perfil propio (1an3ckthc93, H-71): la cuenta sale del token, nunca de la
    /// ruta. Trae además rol, 2FA, si tiene contraseña y si tiene ficha de
    /// clienta en el centro.
    /// </summary>
    [HttpGet("profile")]
    [ProducesResponseType(typeof(ApiResponse<AccountProfileDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetProfile(CancellationToken cancellationToken)
    {
        var result = await _accountService.GetOwnProfileAsync(cancellationToken);

        return result.Success ? Ok(ApiResponse.Ok(result.Data!, Meta)) : FromFailure(result);
    }

    /// <summary>
    /// Edita el perfil propio: nombre, apellidos y teléfono (el email no llega
    /// en el cuerpo ni se cambia). Sincroniza la cuenta con sus fichas de
    /// clienta y de empleada, si existen.
    /// </summary>
    [HttpPut("profile")]
    [ProducesResponseType(typeof(ApiResponse<AccountProfileDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateProfile(
        [FromBody] UpdateAccountProfileRequest request, CancellationToken cancellationToken)
    {
        var invalid = await ValidateAsync(_updateProfileValidator, request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var result = await _accountService.UpdateOwnProfileAsync(request, cancellationToken);

        return result.Success ? Ok(ApiResponse.Ok(result.Data!, Meta)) : FromFailure(result);
    }
}
