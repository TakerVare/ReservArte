using FluentValidation;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ReservArte.API.Auth;
using ReservArte.API.Extensions;
using ReservArte.Application.Common;
using ReservArte.Application.DTOs.Auth;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Interfaces;
using ReservArte.Shared.Api;

namespace ReservArte.API.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : ApiControllerBase
{
    private readonly IAuthService _authService;
    private readonly ICurrentOrganizationService _currentOrganization;
    private readonly IValidator<LoginRequest> _loginValidator;
    private readonly IValidator<RegisterRequest> _registerValidator;
    private readonly IValidator<ForgotPasswordRequest> _forgotValidator;
    private readonly IValidator<ResetPasswordRequest> _resetValidator;
    private readonly IValidator<SetPasswordRequest> _setPasswordValidator;
    private readonly IValidator<MfaVerifyRequest> _mfaVerifyValidator;
    private readonly IHostEnvironment _environment;

    public AuthController(
        IAuthService authService,
        ICurrentOrganizationService currentOrganization,
        IValidator<LoginRequest> loginValidator,
        IValidator<RegisterRequest> registerValidator,
        IValidator<ForgotPasswordRequest> forgotValidator,
        IValidator<ResetPasswordRequest> resetValidator,
        IValidator<SetPasswordRequest> setPasswordValidator,
        IValidator<MfaVerifyRequest> mfaVerifyValidator,
        IHostEnvironment environment)
    {
        _mfaVerifyValidator = mfaVerifyValidator;
        _environment = environment;
        _authService = authService;
        _currentOrganization = currentOrganization;
        _loginValidator = loginValidator;
        _registerValidator = registerValidator;
        _forgotValidator = forgotValidator;
        _resetValidator = resetValidator;
        _setPasswordValidator = setPasswordValidator;
    }

    /// <summary>Login local con email y contraseña (vol. 1 §4.4.1).</summary>
    [HttpPost("login")]
    [EnableRateLimiting(RateLimitingServiceExtensions.LoginPolicy)]
    [ProducesResponseType(typeof(ApiResponse<AuthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var invalid = await ValidateAsync(_loginValidator, request);
        if (invalid is not null)
        {
            return invalid;
        }

        var result = await _authService.LoginAsync(request, OrganizationId, ClientIp);

        if (!result.Success)
        {
            return FromFailure(result);
        }

        // Con 2FA pendiente no hay tokens todavía: la cookie se fija en mfa/verify.
        if (!result.Data!.MfaRequired)
        {
            SetRefreshTokenCookie(result.Data);
        }

        return Ok(ApiResponse.Ok(result.Data, Meta));
    }

    /// <summary>Registro local dentro de la organización resuelta.</summary>
    [HttpPost("register")]
    [EnableRateLimiting(RateLimitingServiceExtensions.RegisterPolicy)]
    [ProducesResponseType(typeof(ApiResponse<AuthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        var invalid = await ValidateAsync(_registerValidator, request);
        if (invalid is not null)
        {
            return invalid;
        }

        var result = await _authService.RegisterAsync(request, OrganizationId, ClientIp);

        if (!result.Success)
        {
            return FromFailure(result);
        }

        SetRefreshTokenCookie(result.Data!);
        return Ok(ApiResponse.Ok(result.Data, Meta));
    }

    /// <summary>
    /// Renovación de tokens con rotación (el refresh usado queda revocado). El
    /// token solo sale de la cookie <c>ra_refresh</c>: el cuerpo ya no se lee
    /// (1an3cktg5zk). Con cookie exige la cabecera anti-CSRF
    /// <c>X-Requested-With: ReservArte</c>; sin cookie, 401 y se borra la
    /// cookie (aunque el cuerpo traiga un token); al fallar la renovación,
    /// también se borra.
    /// </summary>
    [HttpPost("refresh-token")]
    [ProducesResponseType(typeof(ApiResponse<AuthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RefreshToken()
    {
        var fromCookie = RefreshTokenCookie.Read(HttpContext.Request);

        if (fromCookie is null)
        {
            // Sin cookie no hay sesión que renovar, token del cuerpo o no. Se
            // borra la cookie para dejar al navegador en un estado coherente.
            DeleteRefreshTokenCookie();
            return Failure(ErrorCodes.AuthRefreshInvalid,
                "El refresh token es inválido o ha caducado.");
        }

        // La cookie la envía el navegador sola (SameSite=Strict): un sitio
        // tercero no puede forzar la cabecera, así que se exige aquí.
        if (HttpContext.Request.Headers[CsrfHeader] != CsrfValue)
        {
            return Failure(ErrorCodes.AuthCsrfRequired,
                "La renovación con la cookie requiere la cabecera X-Requested-With: ReservArte.");
        }

        var result = await _authService.RefreshTokenAsync(fromCookie, ClientIp);

        if (!result.Success)
        {
            DeleteRefreshTokenCookie();
            return FromFailure(result);
        }

        SetRefreshTokenCookie(result.Data!);
        return Ok(ApiResponse.Ok(result.Data, Meta));
    }

    /// <summary>
    /// Cierra la sesión (1an3cktg5zf): revoca el refresh token de la cookie
    /// <c>ra_refresh</c> y SIEMPRE borra esa cookie. Anónimo, sin cuerpo e
    /// idempotente: sin cookie, o con token revocado o desconocido, responde
    /// el mismo 200. Exige la cabecera anti-CSRF
    /// <c>X-Requested-With: ReservArte</c>; sin ella, 403 y no toca nada.
    /// </summary>
    [HttpPost("logout")]
    [ProducesResponseType(typeof(ApiResponse<object?>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Logout()
    {
        // La cabecera se comprueba antes de tocar la cookie o la base: un 403
        // no revoca ni borra nada.
        if (HttpContext.Request.Headers[CsrfHeader] != CsrfValue)
        {
            return Failure(ErrorCodes.AuthCsrfRequired,
                "El cierre de sesión requiere la cabecera X-Requested-With: ReservArte.");
        }

        var fromCookie = RefreshTokenCookie.Read(HttpContext.Request);

        if (fromCookie is not null)
        {
            await _authService.RevokeRefreshTokenAsync(fromCookie, ClientIp);
        }

        DeleteRefreshTokenCookie();
        return Ok(ApiResponse.Ok<object?>(null, Meta));
    }

    /// <summary>
    /// Canjea el ticket intermedio de 2FA + el código (TOTP o de recuperación)
    /// por el par de tokens definitivo. Anónimo: el usuario aún no tiene sesión.
    /// </summary>
    [HttpPost("mfa/verify")]
    [EnableRateLimiting(RateLimitingServiceExtensions.MfaVerifyPolicy)]
    [ProducesResponseType(typeof(ApiResponse<AuthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> VerifyMfa(MfaVerifyRequest request)
    {
        var invalid = await ValidateAsync(_mfaVerifyValidator, request);
        if (invalid is not null)
        {
            return invalid;
        }

        var result = await _authService.VerifyMfaAsync(
            request.MfaTicket, request.Code, OrganizationId, ClientIp);

        if (!result.Success)
        {
            return FromFailure(result);
        }

        SetRefreshTokenCookie(result.Data!);
        return Ok(ApiResponse.Ok(result.Data, Meta));
    }

    /// <summary>
    /// Solicita la recuperación de contraseña. Responde SIEMPRE igual,
    /// exista o no el email (anti-enumeración). Si el email existe, se envía
    /// un enlace de restablecimiento vía IEmailService (en desarrollo se
    /// escribe a archivo; en producción, SES). El token nunca se registra en logs.
    /// </summary>
    [HttpPost("forgot-password")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request)
    {
        var invalid = await ValidateAsync(_forgotValidator, request);
        if (invalid is not null)
        {
            return invalid;
        }

        await _authService.ForgotPasswordAsync(request.Email, OrganizationId);
        return Ok(ApiResponse.Ok<object>(
            new
            {
                message = "Si el email existe, recibirás instrucciones para restablecer la contraseña.",
            },
            Meta));
    }

    /// <summary>
    /// Restablece la contraseña con el token recibido por email (vol. 1 §4.4.1).
    /// Respuesta opaca ante token/email inválidos (anti-enumeración).
    /// </summary>
    [HttpPost("reset-password")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
    {
        var invalid = await ValidateAsync(_resetValidator, request);
        if (invalid is not null)
        {
            return invalid;
        }
        var result = await _authService.ResetPasswordAsync(request, OrganizationId);
        return result.Success
            ? Ok(ApiResponse.Ok(result.Data!, Meta))
            : FromFailure(result);
    }

    /// <summary>
    /// Establece la contraseña desde la invitación de alta (RA-869f17y68).
    /// Es un endpoint aparte de reset-password porque el token de invitación lo
    /// emite otro proveedor (7 días) y reset-password lo rechazaría.
    /// Respuesta opaca ante enlace inválido, usado o caducado.
    /// </summary>
    [HttpPost("set-password")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> SetPassword(SetPasswordRequest request)
    {
        var invalid = await ValidateAsync(_setPasswordValidator, request);
        if (invalid is not null)
        {
            return invalid;
        }

        var result = await _authService.SetPasswordAsync(request, OrganizationId);

        return result.Success
            ? Ok(ApiResponse.Ok(result.Data!, Meta))
            : FromFailure(result);
    }

    // ── Helpers ───────────────────────────────────────────────────────────

    /// <summary>
    /// Garantizada por TenantMiddleware: ninguna petición llega a /api/*
    /// sin organización resuelta.
    /// </summary>
    private Guid OrganizationId => _currentOrganization.OrganizationId!.Value;

    private string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>
    /// Fija la cookie httpOnly del refresh token (H-64, primer paso de la 6.1).
    /// Desde 1an3cktg5zk el refresh token solo viaja en la cookie. Secure solo
    /// fuera de Development, donde la API va por HTTP.
    /// </summary>
    private void SetRefreshTokenCookie(AuthResponse response) =>
        RefreshTokenCookie.Append(HttpContext.Response, response.RefreshToken,
            response.RefreshTokenExpiresAt, secure: !_environment.IsDevelopment());

    /// <summary>
    /// Borra la cookie del refresh token (refresh fallido y sin token). Toca la
    /// cookie aunque no viniera: deja el estado del navegador consistente.
    /// </summary>
    private void DeleteRefreshTokenCookie() =>
        RefreshTokenCookie.Delete(HttpContext.Response, secure: !_environment.IsDevelopment());

    /// <summary>Cabecera y valor exactos que legitiman un refresh desde la cookie (anti-CSRF).</summary>
    private const string CsrfHeader = "X-Requested-With";
    private const string CsrfValue = "ReservArte";
}
