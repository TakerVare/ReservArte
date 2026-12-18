using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using ReservArte.Application.Common;
using ReservArte.Application.DTOs.Auth;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Common;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Options;
using ReservArte.Infrastructure.Persistence;
using ReservArte.Shared.Api;


namespace ReservArte.Infrastructure.Services;

public class AuthService : IAuthService
{
    private readonly UserManager<User> _userManager;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly AppDbContext _context;
    private readonly JwtOptions _jwtOptions;
    private readonly ICaptchaService _captchaService;
    private readonly LegalDocumentsOptions _legalDocuments;
    private readonly IEmailService _emailService;
    private readonly AppOptions _appOptions;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<AuthService> _logger;
    public AuthService(
        UserManager<User> userManager,
        IJwtTokenService jwtTokenService,
        AppDbContext context,
        IOptions<JwtOptions> jwtOptions,
        ICaptchaService captchaService,
        IOptions<LegalDocumentsOptions> legalDocuments,
        IEmailService emailService,
        IOptions<AppOptions> appOptions,
        IUnitOfWork unitOfWork,
        ILogger<AuthService> logger)
    {
        _userManager = userManager;
        _jwtTokenService = jwtTokenService;
        _context = context;
        _unitOfWork = unitOfWork;
        _jwtOptions = jwtOptions.Value;
        _captchaService = captchaService;
        _legalDocuments = legalDocuments.Value;
        _emailService = emailService;
        _appOptions = appOptions.Value;
        _logger = logger;
    }

    public async Task<Result<AuthResponse>> LoginAsync(
        LoginRequest request, Guid organizationId, string? ipAddress)
    {
        // CAPTCHA: el frontend lo adjunta tras varios intentos fallidos. En
        // dev (Captcha:Enabled = false) VerifyAsync siempre autoriza; con él
        // activo, un token ausente o inválido detiene el login.
        if (!await _captchaService.VerifyAsync(request.Captcha, ipAddress))
        {
            return Result<AuthResponse>.Fail(
                ErrorCodes.GenValidationFailed,
                "La verificación de seguridad (CAPTCHA) no es válida.");
        }

        var user = await _userManager.FindByEmailAsync(EmailNormalizer.Normalize(request.Email));

        // Respuesta opaca idéntica para: usuario inexistente, usuario de
        // otra organización, cuenta solo social (sin contraseña local) o
        // contraseña incorrecta. No filtrar cuál fue el motivo.
        if (user is null ||
            user.OrganizationId != organizationId ||
            !await _userManager.CheckPasswordAsync(user, request.Password))
        {
            return Result<AuthResponse>.Fail(
                ErrorCodes.AuthInvalidCredentials,
                "Email o contraseña incorrectos.");
        }

        // Cuenta bloqueada (p. ej. empleado dado de baja, RA-869f180e5): no se
        // abre sesión. Se responde igual que con credenciales incorrectas para
        // no revelar el estado de la cuenta.
        if (await IsAccountLockedAsync(user))
        {
            _logger.LogInformation(
                "Login rechazado: la cuenta del usuario {UserId} está bloqueada", user.Id);

            return Result<AuthResponse>.Fail(
                ErrorCodes.AuthInvalidCredentials,
                "Email o contraseña incorrectos.");
        }

        // 2FA activo: no se emiten tokens todavía. Se devuelve un ticket
        // intermedio que el cliente canjea en /auth/mfa/verify con el código.
        if (user.TwoFactorEnabled)
        {
            _logger.LogInformation(
                "Login del usuario {UserId} pendiente de segundo factor", user.Id);

            return Result<AuthResponse>.Ok(new AuthResponse
            {
                MfaRequired = true,
                MfaTicket = _jwtTokenService.GenerateMfaTicket(user, organizationId),
            });
        }

        var response = await IssueTokensAsync(user, ipAddress);

        _logger.LogInformation("Login correcto del usuario {UserId}", user.Id);

        return Result<AuthResponse>.Ok(response);
    }

    public async Task<Result<AuthResponse>> RegisterAsync(
        RegisterRequest request, Guid organizationId, string? ipAddress)
    {
        // Consentimiento RGPD: la versión aceptada por el cliente debe coincidir
        // con la vigente en el servidor. Evita registrar una aceptación sobre
        // documentos obsoletos (p. ej. un navegador con una versión cacheada).
        if (request.AcceptedTermsVersion != _legalDocuments.TermsVersion ||
            request.AcceptedPrivacyVersion != _legalDocuments.PrivacyVersion)
        {
            return Result<AuthResponse>.Fail(
                ErrorCodes.GenValidationFailed,
                "Los documentos legales se han actualizado. Recarga la página y revisa la versión vigente.");
        }

        // Tratamiento de datos para gestionar las citas: el único consentimiento
        // obligatorio del catálogo. Sin él no hay alta, y nunca se da por
        // otorgado sin que la persona lo marque (RA-869f1xc2n).
        if (!request.AcceptedDataProcessing)
        {
            return Result<AuthResponse>.Fail(
                ErrorCodes.GenValidationFailed,
                "Debes aceptar el tratamiento de tus datos para gestionar tus citas.");
        }

        // Cuenta, ficha de cliente y consentimiento en UNA transacción
        // (RA-869f1xc2n, patrón RA-869f1811u): antes el registro dejaba una
        // cuenta Customer sin ficha. Todo se construye dentro de la operación:
        // con reintentos de conexión puede ejecutarse más de una vez.
        var created = await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var now = DateTime.UtcNow;

            var newUser = new User
            {
                OrganizationId = organizationId,
                FirstName = request.FirstName,
                LastName = request.LastName,
                // Forma canónica (H-37): la ficha de cliente hereda este email.
                UserName = EmailNormalizer.Normalize(request.Email),
                Email = EmailNormalizer.Normalize(request.Email),
                PhoneNumber = request.Phone,
                // Quien se registra desde la web pública es un CLIENTE que reserva,
                // no personal del centro (RA-869f18116). Antes nacía como
                // "employee", lo que habría abierto el backoffice a cualquier
                // registrado en cuanto existieran los [Authorize(Roles = …)].
                // Elevar el rol es una operación explícita del backoffice.
                Rol = Roles.DefaultForPublicRegistration,
                // Consentimiento RGPD verificado contra las versiones vigentes.
                AcceptedTermsVersion = _legalDocuments.TermsVersion,
                AcceptedPrivacyVersion = _legalDocuments.PrivacyVersion,
                ConsentAcceptedAt = now,
            };

            var identityResult = await _userManager.CreateAsync(newUser, request.Password);

            if (!identityResult.Succeeded)
            {
                return RegisterFailure(identityResult);
            }

            _context.Customers.Add(NewCustomerProfile(newUser));
            _context.CustomerConsents.Add(new CustomerConsent
            {
                OrganizationId = organizationId,
                CustomerId = newUser.Id,
                ConsentType = CustomerConsentTypes.DataProcessing,
                IsGranted = true,
                GrantedAt = now,
            });

            await _context.SaveChangesAsync(ct);

            return Result<User>.Ok(newUser);
        });

        if (!created.Success)
        {
            return Result<AuthResponse>.Fail(
                created.ErrorCode!, created.ErrorMessage!, created.ErrorDetails);
        }

        var user = created.Data!;

        // Los tokens se emiten tras confirmar el alta. Si esto falla, la cuenta
        // ya existe y la persona puede iniciar sesión con ella.
        var response = await IssueTokensAsync(user, ipAddress);

        _logger.LogInformation("Registro correcto del usuario {UserId}", user.Id);

        return Result<AuthResponse>.Ok(response);
    }

    public async Task<Result<AuthResponse>> RefreshTokenAsync(
        string refreshToken, string? ipAddress)
    {
        var stored = await _context.RefreshTokens
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.Token == refreshToken);

        if (stored is null || stored.IsRevoked || stored.ExpiresAt <= DateTime.UtcNow)
        {
            return Result<AuthResponse>.Fail(
                ErrorCodes.AuthRefreshInvalid,
                "El refresh token no es válido o ha expirado.");
        }

        // La cuenta pudo bloquearse después de emitir este token: sin esta
        // comprobación, una sesión viva se renovaría indefinidamente
        // (RA-869f180e5).
        if (await IsAccountLockedAsync(stored.User))
        {
            return Result<AuthResponse>.Fail(
                ErrorCodes.AuthRefreshInvalid,
                "El refresh token no es válido o ha expirado.");
        }

        // Rotación (vol. 2 §9.2.2): el token usado se revoca y se emite un
        // par nuevo. El SaveChanges de IssueTokensAsync persiste ambas cosas.
        stored.IsRevoked = true;

        var response = await IssueTokensAsync(stored.User, ipAddress);

        return Result<AuthResponse>.Ok(response);
    }

    public async Task RevokeRefreshTokenAsync(string refreshToken, string? ipAddress)
    {
        var stored = await _context.RefreshTokens
            .FirstOrDefaultAsync(rt => rt.Token == refreshToken);

        // Desconocido o ya revocado: nada que hacer. El endpoint es idempotente
        // y no diferencia entre esos casos, para no revelar el estado de una
        // sesión ajena al dispositivo que llama.
        if (stored is null || stored.IsRevoked)
        {
            return;
        }

        // Solo ESTE token: cerrar sesión en un dispositivo no revoca los
        // refrescos de los demás.
        stored.IsRevoked = true;
        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Refresh token revocado en el logout del usuario {UserId} (IP {Ip})",
            stored.UserId, ipAddress);
    }

    public async Task<Result<AuthResponse>> VerifyMfaAsync(
    string mfaTicket, string code, Guid organizationId, string? ipAddress)
    {
        // 1) El ticket debe ser un JWT válido (firma/emisor/audiencia/vigencia)
        //    y llevar la marca mfa_pending. ValidateToken cubre lo primero.
        var principal = _jwtTokenService.ValidateToken(mfaTicket);

        if (principal is null ||
            principal.FindFirst(JwtTokenService.MfaPendingClaimType) is null)
        {
            return Result<AuthResponse>.Fail(
                ErrorCodes.AuthInvalidCredentials,
                "El ticket de verificación no es válido o ha caducado.");
        }

        // 2) El sujeto del ticket debe existir, tener 2FA activo y pertenecer
        //    a la organización de la petición (coherencia multi-tenant)
        var userId = principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        var user = userId is null ? null : await _userManager.FindByIdAsync(userId);

        if (user is null ||
            !user.TwoFactorEnabled ||
            user.OrganizationId != organizationId)
        {
            return Result<AuthResponse>.Fail(
                ErrorCodes.AuthInvalidCredentials,
                "El ticket de verificación no es válido.");
        }

        // La cuenta pudo bloquearse entre el login y la verificación del
        // segundo factor (RA-869f180e5).
        if (await IsAccountLockedAsync(user))
        {
            return Result<AuthResponse>.Fail(
                ErrorCodes.AuthInvalidCredentials,
                "El ticket de verificación no es válido.");
        }

        // 3) El código: primero TOTP; si no cuela, se intenta como código de
        //    recuperación (un solo uso). El de recuperación se implementa por
        //    completo en la Fase 3; aquí ya queda cableado el canje.
        var sanitized = code.Replace(" ", string.Empty);

        var totpValid = await _userManager.VerifyTwoFactorTokenAsync(
            user, _userManager.Options.Tokens.AuthenticatorTokenProvider, sanitized);

        var accepted = totpValid;

        if (!totpValid)
        {
            var redeem = await _userManager.RedeemTwoFactorRecoveryCodeAsync(user, sanitized);
            accepted = redeem.Succeeded;
        }

        if (!accepted)
        {
            return Result<AuthResponse>.Fail(
                ErrorCodes.AuthMfaInvalid,
                "El código no es correcto.");
        }

        // 4) Segundo factor superado: se emite el par definitivo
        var response = await IssueTokensAsync(user, ipAddress);

        _logger.LogInformation(
            "Verificación de segundo factor correcta para el usuario {UserId}", user.Id);

        return Result<AuthResponse>.Ok(response);
    }

    public async Task<Result<AuthResponse>> ExternalLoginAsync(
        string provider,
        string providerKey,
        string? email,
        string? firstName,
        string? lastName,
        Guid organizationId,
        string? ipAddress)
    {
        // 1) ¿Existe ya el vínculo proveedor+sujeto en AspNetUserLogins?
        var user = await _userManager.FindByLoginAsync(provider, providerKey);

        if (user is not null)
        {
            if (user.OrganizationId != organizationId)
            {
                // Cuenta de otra organización: respuesta opaca, sin detalles
                return Result<AuthResponse>.Fail(
                    ErrorCodes.AuthInvalidCredentials,
                    "No se pudo completar el inicio de sesión.");
            }

            // TODO(RA-869d7ezgy): si user.TwoFactorEnabled, estado intermedio
            // mfa_required antes de emitir tokens (mismo criterio que el login local)

            if (await IsAccountLockedAsync(user))
            {
                return Result<AuthResponse>.Fail(
                    ErrorCodes.AuthInvalidCredentials,
                    "No se pudo completar el inicio de sesión.");
            }

            var existingResponse = await IssueTokensAsync(user, ipAddress);

            _logger.LogInformation(
                "Login social correcto ({Provider}) del usuario {UserId}", provider, user.Id);

            return Result<AuthResponse>.Ok(existingResponse);
        }

        // Sin vínculo previo: el email del IdP es imprescindible para
        // vincular o crear cuenta
        if (string.IsNullOrWhiteSpace(email))
        {
            return Result<AuthResponse>.Fail(
                ErrorCodes.GenValidationFailed,
                "El proveedor no ha facilitado un email verificado.");
        }

        // Forma canónica (H-37): la cuenta y la ficha de cliente se crean con este email.
        email = EmailNormalizer.Normalize(email);

        // 2) ¿Existe un usuario con ese email? → vincular proveedor (§4.4.1:
        //    mismo email = enlazar a la cuenta existente)
        user = await _userManager.FindByEmailAsync(email);

        if (user is not null)
        {
            if (user.OrganizationId != organizationId)
            {
                return Result<AuthResponse>.Fail(
                    ErrorCodes.AuthInvalidCredentials,
                    "No se pudo completar el inicio de sesión.");
            }

            var linkResult = await _userManager.AddLoginAsync(
                user, new UserLoginInfo(provider, providerKey, provider));

            if (!linkResult.Succeeded)
            {
                var linkErrors = string.Join("; ", linkResult.Errors.Select(e => e.Description));
                _logger.LogWarning(
                    "No se pudo vincular {Provider} al usuario {UserId}: {Errors}",
                    provider, user.Id, linkErrors);

                return Result<AuthResponse>.Fail(
                    ErrorCodes.AuthInvalidCredentials,
                    "No se pudo completar el inicio de sesión.");
            }

            _logger.LogInformation(
                "Proveedor {Provider} vinculado al usuario existente {UserId}", provider, user.Id);
        }
        else
        {
            // 3) Alta de cuenta solo-social: sin contraseña local
            //    (PasswordHash NULL, previsto en el esquema — vol. 1 §5).
            //    Cuenta, vínculo con el proveedor y ficha de cliente en UNA
            //    transacción (RA-869f1xc2n). El alta social no pasa por el
            //    formulario de registro, así que no registra consentimientos
            //    granulares: data_processing queda pendiente de recabar.
            var created = await _unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var newUser = new User
                {
                    OrganizationId = organizationId,
                    FirstName = firstName ?? string.Empty,
                    LastName = lastName ?? string.Empty,
                    UserName = email,
                    Email = email,
                    // El email llega verificado por el IdP (Google solo emite
                    // emails verificados; Apple entrega email real o relay propio)
                    EmailConfirmed = true,
                    // Mismo criterio que el registro local (RA-869f18116).
                    Rol = Roles.DefaultForPublicRegistration,
                };

                var createResult = await _userManager.CreateAsync(newUser);

                if (!createResult.Succeeded)
                {
                    return SocialSignupFailure(provider, "crear la cuenta", createResult);
                }

                // Antes su resultado se ignoraba: un vínculo rechazado dejaba una
                // cuenta social a la que no se podía volver a entrar.
                var linkResult = await _userManager.AddLoginAsync(
                    newUser, new UserLoginInfo(provider, providerKey, provider));

                if (!linkResult.Succeeded)
                {
                    return SocialSignupFailure(provider, "vincular el proveedor", linkResult);
                }

                _context.Customers.Add(NewCustomerProfile(newUser));
                await _context.SaveChangesAsync(ct);

                return Result<User>.Ok(newUser);
            });

            if (!created.Success)
            {
                return Result<AuthResponse>.Fail(created.ErrorCode!, created.ErrorMessage!);
            }

            user = created.Data!;

            _logger.LogInformation(
                "Cuenta solo-social creada ({Provider}) para el usuario {UserId}", provider, user.Id);
        }

        var response = await IssueTokensAsync(user, ipAddress);

        return Result<AuthResponse>.Ok(response);
    }

    public async Task ForgotPasswordAsync(string email, Guid organizationId)
    {
        var user = await _userManager.FindByEmailAsync(EmailNormalizer.Normalize(email));

        if (user is null || user.OrganizationId != organizationId)
        {
            // Anti-enumeración: el llamador responde igual exista o no
            return;
        }

        var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);

        // El token de Identity puede contener caracteres no seguros para URL
        // (+, /, =): se codifica para el enlace y se decodifica al recibirlo.
        var encodedToken = Uri.EscapeDataString(resetToken);
        var resetLink = $"{_appOptions.FrontendBaseUrl}/reset-password/{encodedToken}";

        await _emailService.SendAsync(new EmailMessage
        {
            To = user.Email!,
            Subject = "Restablece tu contraseña",
            Body =
                $"Hola {user.FirstName},\n\n" +
                "Has solicitado restablecer tu contraseña. Abre este enlace para continuar:\n\n" +
                $"{resetLink}\n\n" +
                "Si no has sido tú, ignora este mensaje.",
            IsHtml = false,
        });

        // NUNCA registrar el token: el log solo deja constancia del proceso.
        _logger.LogInformation(
            "Solicitud de recuperación de contraseña procesada para el usuario {UserId}",
            user.Id);
    }


    public async Task<Result<object>> ResetPasswordAsync(
        ResetPasswordRequest request, Guid organizationId)
    {
        var user = await _userManager.FindByEmailAsync(EmailNormalizer.Normalize(request.Email));
        // Anti-enumeración coherente con forgot: no revelar si el email existe
        // ni si pertenece a otra organización. Token inválido => mismo error.
        if (user is null || user.OrganizationId != organizationId)
        {
            return Result<object>.Fail(
                ErrorCodes.AuthInvalidCredentials,
                "El enlace de restablecimiento no es válido o ha caducado.");
        }

        // El cliente normal (SPA) envía el token EN CLARO: Vue Router ya
        // decodificó el segmento de la URL. UnescapeDataString se conserva por
        // tolerancia con clientes que lo envíen URL-encoded (p. ej. pruebas
        // manuales) y es inocuo sobre un token ya decodificado: los tokens de
        // Identity son base64 (sin '%', y '+' no se transforma aquí — eso lo
        // haría UrlDecode, no UnescapeDataString).
        var decodedToken = Uri.UnescapeDataString(request.Token);
        var result = await _userManager.ResetPasswordAsync(user, decodedToken, request.NewPassword);
        if (!result.Succeeded)
        {
            // Token inválido/caducado o contraseña que no cumple la política de
            // Identity. Mensaje opaco para el token; detalle para la contraseña.
            if (result.Errors.Any(e => e.Code.Contains("Password")))
            {
                var details = result.Errors
                    .Where(e => e.Code.Contains("Password"))
                    .Select(e => new ApiErrorDetail
                    {
                        Field = "newPassword",
                        Code = e.Code,
                        Message = e.Description,
                    })
                    .ToList();
                return Result<object>.Fail(
                    ErrorCodes.GenValidationFailed,
                    "La contraseña no cumple los requisitos.",
                    details);
            }
            return Result<object>.Fail(
                ErrorCodes.AuthInvalidCredentials,
                "El enlace de restablecimiento no es válido o ha caducado.");
        }

        _logger.LogInformation(
            "Contraseña restablecida para el usuario {UserId}", user.Id);
        return Result<object>.Ok(new { message = "Contraseña actualizada correctamente." });
    }

    public async Task<Result<object>> SetPasswordAsync(
        SetPasswordRequest request, Guid organizationId)
    {
        var user = await _userManager.FindByEmailAsync(EmailNormalizer.Normalize(request.Email));

        // Respuesta opaca, mismo criterio que el reset: no se revela si el
        // email existe, si es de otra organización o si el enlace ya se usó.
        if (user is null || user.OrganizationId != organizationId)
        {
            return InvalidInvitation();
        }

        // La invitación solo sirve para cuentas sin credencial: quien ya la
        // estableció debe pasar por «he olvidado mi contraseña».
        if (await _userManager.HasPasswordAsync(user))
        {
            return InvalidInvitation();
        }

        // Igual que en el reset: el token llega en claro desde la SPA (Vue
        // Router ya decodificó el segmento); UnescapeDataString es tolerancia
        // para clientes que lo manden encoded y es inocuo sobre base64.
        var token = Uri.UnescapeDataString(request.Token);

        var tokenValid = await _userManager.VerifyUserTokenAsync(
            user,
            InvitationTokenDefaults.ProviderName,
            InvitationTokenDefaults.Purpose,
            token);

        if (!tokenValid)
        {
            return InvalidInvitation();
        }

        // Contraseña y sello en UNA transacción (RA-869f1811u): el UserManager
        // guarda en cada operación, así que sin ella un sello rechazado dejaba
        // la contraseña puesta y el reintento daba «enlace no válido». Un
        // fallo de cualquiera de las dos deshace todo y el enlace sigue vivo.
        var done = await _unitOfWork.ExecuteInTransactionAsync(async _ =>
        {
            var result = await _userManager.AddPasswordAsync(user, request.NewPassword);

            if (!result.Succeeded)
            {
                if (result.Errors.Any(e => e.Code.Contains("Password")))
                {
                    var details = result.Errors
                        .Where(e => e.Code.Contains("Password"))
                        .Select(e => new ApiErrorDetail
                        {
                            Field = "newPassword",
                            Code = e.Code,
                            Message = e.Description,
                        })
                        .ToList();

                    return Result<object>.Fail(
                        ErrorCodes.GenValidationFailed,
                        "La contraseña no cumple los requisitos.",
                        details);
                }

                return InvalidInvitation();
            }

            // Un solo uso: los tokens de Identity van firmados con el security
            // stamp, así que renovarlo invalida el enlace aunque no haya caducado.
            var stampResult = await _userManager.UpdateSecurityStampAsync(user);

            if (!stampResult.Succeeded)
            {
                _logger.LogWarning(
                    "No se pudo renovar el sello de seguridad al establecer la contraseña del usuario {UserId}: {ErrorCodes}",
                    user.Id, string.Join(", ", stampResult.Errors.Select(e => e.Code)));

                return Result<object>.Fail(
                    ErrorCodes.GenInternalError,
                    "No se pudo establecer la contraseña. Inténtalo de nuevo.");
            }

            return Result<object>.Ok(new { message = "Contraseña establecida correctamente." });
        });

        if (!done.Success)
        {
            return done;
        }

        _logger.LogInformation(
            "Contraseña establecida desde la invitación para el usuario {UserId}", user.Id);

        return Result<object>.Ok(new { message = "Contraseña establecida correctamente." });
    }

    /// <summary>
    /// Ficha de cliente de un alta pública (RA-869f1xc2n): comparte el Id de la
    /// cuenta, copia sus datos y toma los valores por defecto del catálogo. Nace
    /// <c>new</c>, como toda ficha (RA-869d7f369).
    /// </summary>
    private static Customer NewCustomerProfile(User user) => new()
    {
        Id = user.Id,
        OrganizationId = user.OrganizationId,
        FirstName = user.FirstName,
        LastName = user.LastName,
        Email = user.Email!,
        Phone = user.PhoneNumber,
        Category = CustomerCategories.New,
        PreferredContactMethod = CustomerContactMethods.Email,
    };

    /// <summary>Traduce un rechazo de Identity en el registro local.</summary>
    private static Result<User> RegisterFailure(IdentityResult identityResult)
    {
        if (identityResult.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
        {
            return Result<User>.Fail(
                ErrorCodes.GenConflict,
                "Ya existe una cuenta con ese email.");
        }

        // Resto de errores de Identity (política de contraseña, formato):
        // detalle por campo con la convención { field, code, message }
        var details = identityResult.Errors
            .Select(e => new ApiErrorDetail
            {
                Field = e.Code.Contains("Password") ? "password" : "email",
                Code = e.Code,
                Message = e.Description,
            })
            .ToList();

        return Result<User>.Fail(
            ErrorCodes.GenValidationFailed,
            "El registro no supera las validaciones.",
            details);
    }

    /// <summary>Rechazo de Identity en el alta social: se registra y se responde opaco.</summary>
    private Result<User> SocialSignupFailure(string provider, string step, IdentityResult identityResult)
    {
        _logger.LogWarning(
            "Alta solo-social ({Provider}) rechazada al {Step}: {Errors}",
            provider, step, string.Join("; ", identityResult.Errors.Select(e => e.Description)));

        return Result<User>.Fail(
            ErrorCodes.AuthInvalidCredentials,
            "No se pudo completar el inicio de sesión.");
    }

    private static Result<object> InvalidInvitation() =>
        Result<object>.Fail(
            ErrorCodes.AuthInvalidCredentials,
            "El enlace de invitación no es válido o ha caducado.");

    /// <summary>
    /// Cuenta deshabilitada mediante el lockout de Identity. Es el mecanismo
    /// con el que la baja de un empleado cierra su acceso (RA-869f180e5): el
    /// lockout NO se usa aquí como contador de intentos fallidos —el control
    /// de fuerza bruta es el rate limiting por IP (RA-869d7ezkp)—, sino como
    /// interruptor de cuenta.
    /// </summary>
    private Task<bool> IsAccountLockedAsync(User user) =>
        _userManager.IsLockedOutAsync(user);

    private async Task<AuthResponse> IssueTokensAsync(User user, string? ipAddress)
    {
        var accessToken = _jwtTokenService.GenerateAccessToken(user, user.OrganizationId);
        var refreshToken = _jwtTokenService.GenerateRefreshToken();
        var expiresAt = DateTime.UtcNow.AddDays(_jwtOptions.RefreshTokenDays);

        _context.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = refreshToken,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = expiresAt,
            IsRevoked = false,
            CreatedByIp = ipAddress,
        });

        await _context.SaveChangesAsync();

        return new AuthResponse
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            RefreshTokenExpiresAt = expiresAt,
            User = new UserDto
            {
                Id = user.Id,
                Email = user.Email ?? string.Empty,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Rol = user.Rol,
            },
        };
    }
}
