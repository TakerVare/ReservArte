using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using ReservArte.API.Auth;
using ReservArte.Application.DTOs.Account;
using ReservArte.Application.DTOs.Customers;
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
    private readonly IValidator<ChangeAccountPasswordRequest> _changePasswordValidator;
    private readonly IHostEnvironment _environment;

    public AccountController(
        IAccountService accountService,
        IValidator<UpdateAccountProfileRequest> updateProfileValidator,
        IValidator<ChangeAccountPasswordRequest> changePasswordValidator,
        IHostEnvironment environment)
    {
        _accountService = accountService;
        _updateProfileValidator = updateProfileValidator;
        _changePasswordValidator = changePasswordValidator;
        _environment = environment;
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

    /// <summary>
    /// Cambia la contraseña de la cuenta del token (1an3ckthc94). Nunca 401
    /// para errores de negocio (la SPA cerraría la sesión): 400 con la
    /// contraseña actual incorrecta o la nueva fuera de política, 409 si la
    /// cuenta solo entra con un proveedor social. Con éxito revoca las demás
    /// sesiones y fija el refresh token nuevo en la cookie <c>ra_refresh</c>:
    /// el token nunca va en el JSON, el cuerpo solo lleva
    /// <c>{ changed: true }</c>.
    /// </summary>
    [HttpPost("change-password")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangeAccountPasswordRequest request, CancellationToken cancellationToken)
    {
        var invalid = await ValidateAsync(_changePasswordValidator, request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var result = await _accountService.ChangeOwnPasswordAsync(
            request, HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken);

        if (!result.Success)
        {
            return FromFailure(result);
        }

        // El token solo viaja en la cookie httpOnly acotada a /api/v1/auth
        // (H-64); Secure solo fuera de Development, donde la API va por HTTPS.
        RefreshTokenCookie.Append(HttpContext.Response, result.Data!.RefreshToken,
            result.Data.RefreshTokenExpiresAt, secure: !_environment.IsDevelopment());

        return Ok(ApiResponse.Ok<object>(new { changed = true }, Meta));
    }

    // ── Consentimientos propios (1an3ckthc95) ─────────────────────────────

    /// <summary>
    /// Consentimientos de la ficha de clienta de la cuenta del token: todas las
    /// finalidades, también las nunca dadas, en el orden de
    /// <c>CustomerConsentTypes.All</c>. Cualquier rol con ficha propia los gestiona
    /// aquí; la regla Admin/Manager de <c>/customers</c> es para gestionar a otras.
    /// Sin ficha → 404 GEN_NOT_FOUND.
    /// </summary>
    [HttpGet("consents")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<CustomerConsentDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetConsents(CancellationToken cancellationToken)
    {
        var result = await _accountService.GetOwnConsentsAsync(cancellationToken);

        return result.Success ? Ok(ApiResponse.Ok(result.Data!, Meta)) : FromFailure(result);
    }

    /// <summary>
    /// Da o retira una finalidad del consentimiento de la propia ficha, con la
    /// misma lógica que la gestión de Clientes (retirar <c>data_processing</c> da
    /// de baja la ficha, H-47). Devuelve la lista completa: la pantalla la
    /// pinta entera. Finalidad desconocida → 400 <c>consentType</c>
    /// <c>UnknownConsent</c>; sin ficha → 404.
    /// </summary>
    [HttpPut("consents/{consentType}")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<CustomerConsentDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetConsent(
        string consentType, [FromBody] UpdateConsentRequest request, CancellationToken cancellationToken)
    {
        var result = await _accountService.SetOwnConsentAsync(consentType, request, cancellationToken);

        return result.Success ? Ok(ApiResponse.Ok(result.Data!, Meta)) : FromFailure(result);
    }

    // ── Supresión de datos (1an3ckthc96, H-71) ─────────────────────────────

    /// <summary>
    /// La cuenta del token pide la supresión de sus datos (H-71): el centro
    /// recibe un email a su dirección de contacto y durante el piloto lo
    /// tramita a mano. Sin cuerpo. La API no borra ni da de baja nada. Centro
    /// sin email de contacto → 409 GEN_CONFLICT, sin enviar nada.
    /// </summary>
    [HttpPost("deletion-request")]
    [ProducesResponseType(typeof(ApiResponse<AccountDeletionRequestResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RequestDataDeletion(CancellationToken cancellationToken)
    {
        var result = await _accountService.RequestDataDeletionAsync(cancellationToken);

        return result.Success ? Ok(ApiResponse.Ok(result.Data!, Meta)) : FromFailure(result);
    }
}
