using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReservArte.Application.Common;
using ReservArte.Application.DTOs.Account;
using ReservArte.Application.DTOs.Customers;
using ReservArte.Application.Interfaces;
using ReservArte.Application.Mapping;
using ReservArte.Domain.Entities;
using ReservArte.Domain.Interfaces;
using ReservArte.Infrastructure.Options;
using ReservArte.Infrastructure.Persistence;
using ReservArte.Shared.Api;

namespace ReservArte.Infrastructure.Services;

/// <summary>
/// Perfil propio de la cuenta autenticada (1an3ckthc93, H-71): leer y editar
/// el nombre, apellidos y teléfono de la cuenta del token.
///
/// Como en Clientes y Empleados, las fichas comparten la clave con la cuenta:
/// un <c>User</c> puede tener ficha <c>Customer</c> y ficha <c>Employee</c> con
/// el mismo Id. Editar el perfil actualiza la cuenta y, si existen, ambas
/// fichas, en una sola transacción (RA-869f1811u). El email de acceso no se
/// cambia aquí: ni llega en el cuerpo ni se toca la cuenta de acceso para ello.
///
/// Los consentimientos propios (1an3ckthc95) operan sobre la ficha de clienta
/// con el mismo Id que la cuenta del token, en su centro; la escritura reutiliza
/// la lógica del módulo de Clientes (<c>SetConsentAsync</c>) sin duplicarla.
/// </summary>
public class AccountService : IAccountService
{
    private readonly ICustomerRepository _customerRepository;
    private readonly ICustomerService _customerService;
    private readonly IEmployeeRepository _employeeRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly UserManager<User> _userManager;
    private readonly ICurrentUserService _currentUser;
    private readonly AppDbContext _context;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly JwtOptions _jwtOptions;
    private readonly IEmailService _emailService;
    private readonly IOrganizationRepository _organizationRepository;
    private readonly ILogger<AccountService> _logger;

    public AccountService(
        ICustomerRepository customerRepository,
        ICustomerService customerService,
        IEmployeeRepository employeeRepository,
        IUnitOfWork unitOfWork,
        UserManager<User> userManager,
        ICurrentUserService currentUser,
        AppDbContext context,
        IJwtTokenService jwtTokenService,
        IOptions<JwtOptions> jwtOptions,
        IEmailService emailService,
        IOrganizationRepository organizationRepository,
        ILogger<AccountService> logger)
    {
        _customerRepository = customerRepository;
        _customerService = customerService;
        _employeeRepository = employeeRepository;
        _unitOfWork = unitOfWork;
        _userManager = userManager;
        _currentUser = currentUser;
        _context = context;
        _jwtTokenService = jwtTokenService;
        _jwtOptions = jwtOptions.Value;
        _emailService = emailService;
        _organizationRepository = organizationRepository;
        _logger = logger;
    }

    public async Task<Result<AccountProfileDto>> GetOwnProfileAsync(
        CancellationToken cancellationToken = default)
    {
        var user = await FindOwnUserAsync();

        if (user is null)
        {
            return SesiónNoVálida<AccountProfileDto>();
        }

        var hasCustomerProfile =
            await _customerRepository.GetByIdAsync(user.Id, cancellationToken) is not null;
        var hasPassword = await _userManager.HasPasswordAsync(user);

        return Result<AccountProfileDto>.Ok(ToProfileDto(user, hasPassword, hasCustomerProfile));
    }

    public async Task<Result<AccountProfileDto>> UpdateOwnProfileAsync(
        UpdateAccountProfileRequest request, CancellationToken cancellationToken = default)
    {
        var user = await FindOwnUserAsync();

        if (user is null)
        {
            return SesiónNoVálida<AccountProfileDto>();
        }

        var firstName = request.FirstName.Trim();
        var lastName = request.LastName.Trim();
        var phone = string.IsNullOrWhiteSpace(request.Phone)
            ? null
            : PhoneNumbers.ToE164(request.Phone);

        if (!string.IsNullOrWhiteSpace(request.Phone) && phone is null)
        {
            // Pasó la validación de formato de entrada pero no es un E.164
            // reconocible: 400 en el campo, como el resto de validaciones.
            return Result<AccountProfileDto>.Fail(
                ErrorCodes.GenValidationFailed,
                "La petición no supera las validaciones.",
                new List<ApiErrorDetail>
                {
                    new()
                    {
                        Field = "phone",
                        Code = "InvalidPhone",
                        Message = "El teléfono no tiene un formato válido.",
                    },
                });
        }

        // Cuenta y fichas en UNA transacción, comprobando el resultado de
        // Identity (RA-869f1811u): un cambio que Identity rechaza queda en el
        // contexto compartido y el guardado de las fichas lo persistiría.
        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var customer = await _customerRepository.GetByIdAsync(user.Id, ct);
            var employee = await _employeeRepository.GetByIdAsync(user.Id, ct);

            user.FirstName = firstName;
            user.LastName = lastName;
            user.PhoneNumber = phone;
            user.UpdatedAt = DateTime.UtcNow;

            var identityResult = await _userManager.UpdateAsync(user);

            if (!identityResult.Succeeded)
            {
                return FalloIdentity<AccountProfileDto>(identityResult);
            }

            if (customer is not null)
            {
                customer.FirstName = firstName;
                customer.LastName = lastName;
                customer.Phone = phone;
                _customerRepository.Update(customer);
            }

            if (employee is not null)
            {
                employee.FirstName = firstName;
                employee.LastName = lastName;
                employee.Phone = phone;
                _employeeRepository.Update(employee);
            }

            // Ambos repositorios comparten el contexto de la petición; un solo
            // guardado confirma cuenta y fichas.
            await _customerRepository.SaveChangesAsync(ct);

            var hasPassword = await _userManager.HasPasswordAsync(user);

            return Result<AccountProfileDto>.Ok(
                ToProfileDto(user, hasPassword, customer is not null));
        }, cancellationToken);
    }

    public async Task<Result<PasswordChangeResult>> ChangeOwnPasswordAsync(
        ChangeAccountPasswordRequest request, string? ipAddress, CancellationToken cancellationToken = default)
    {
        var user = await FindOwnUserAsync();

        if (user is null)
        {
            return SesiónNoVálida<PasswordChangeResult>();
        }

        // Cuenta bloqueada (p. ej. empleado dado de baja, RA-869f180e5): no se
        // permite cambiar la contraseña. 403, no cierra la sesión en la SPA.
        if (await _userManager.IsLockedOutAsync(user))
        {
            return Result<PasswordChangeResult>.Fail(
                ErrorCodes.GenForbidden,
                "No tienes permiso para realizar esta operación.");
        }

        if (!await _userManager.HasPasswordAsync(user))
        {
            // Cuenta solo social: resultado de negocio 409, nunca 401 (la SPA
            // cerraría la sesión).
            return Result<PasswordChangeResult>.Fail(
                ErrorCodes.AuthPasswordNotSet,
                "Tu cuenta entra con Google, Apple o Instagram; no tiene contraseña.");
        }

        if (!await _userManager.CheckPasswordAsync(user, request.CurrentPassword))
        {
            // 400 en su campo, nunca 401: la SPA cierra la sesión ante un 401
            // y esto es un error del dato, no de la sesión.
            return Result<PasswordChangeResult>.Fail(
                ErrorCodes.GenValidationFailed,
                "La petición no supera las validaciones.",
                new List<ApiErrorDetail>
                {
                    new()
                    {
                        Field = "currentPassword",
                        Code = "InvalidCurrentPassword",
                        Message = "La contraseña actual no es correcta.",
                    },
                });
        }

        // Política de Identity (mínimo 8 + mayúscula, minúscula, dígito y
        // símbolo): 400 en newPassword, sin tocar nada.
        var policy = await ValidarPoliticaPasswordAsync(user, request.NewPassword);

        if (!policy.Succeeded)
        {
            return Result<PasswordChangeResult>.Fail(
                ErrorCodes.GenValidationFailed,
                "La petición no supera las validaciones.",
                policy.Errors.Select(DetallePoliticaPassword).ToList());
        }

        // ChangePasswordAsync lo rechaza igual que la política: la nueva no
        // puede ser la actual.
        if (await _userManager.CheckPasswordAsync(user, request.NewPassword))
        {
            // Cambio de Identity con la misma contraseña: 400 como el resto
            // de rechazos de política.
            return Result<PasswordChangeResult>.Fail(
                ErrorCodes.GenValidationFailed,
                "La petición no supera las validaciones.",
                new List<ApiErrorDetail>
                {
                    new()
                    {
                        Field = "newPassword",
                        Code = "DuplicatePassword",
                        Message = "La nueva contraseña no puede ser igual a la actual.",
                    },
                });
        }

        // Cambio de Identity + cierre de las demás sesiones + refresh nuevo de
        // este dispositivo, todo en UNA transacción (RA-869f1811u). La cookie
        // ra_refresh está acotada a /api/v1/auth y no llega a este endpoint,
        // así que no se distingue el token de este equipo: se revocan todos
        // los vigentes y se emite uno nuevo; este dispositivo sigue dentro
        // con la cookie nueva y el access token que ya tiene.
        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var identityResult = await _userManager.ChangePasswordAsync(
                user, request.CurrentPassword, request.NewPassword);

            if (!identityResult.Succeeded)
            {
                return FalloIdentity<PasswordChangeResult>(identityResult);
            }

            var tokensVigentes = await _context.RefreshTokens
                .Where(rt => rt.UserId == user.Id && !rt.IsRevoked)
                .ToListAsync(ct);

            foreach (var token in tokensVigentes)
            {
                token.IsRevoked = true;
            }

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

            await _context.SaveChangesAsync(ct);

            return Result<PasswordChangeResult>.Ok(new PasswordChangeResult
            {
                RefreshToken = refreshToken,
                RefreshTokenExpiresAt = expiresAt,
            });
        }, cancellationToken);
    }

    // ── Consentimientos propios (1an3ckthc95) ─────────────────────────────

    public async Task<Result<IReadOnlyList<CustomerConsentDto>>> GetOwnConsentsAsync(
        CancellationToken cancellationToken = default)
    {
        var user = await FindOwnUserAsync();

        if (user is null)
        {
            return SesiónNoVálida<IReadOnlyList<CustomerConsentDto>>();
        }

        // La ficha es la de clienta con el mismo Id que la cuenta, en su centro
        // (el filtro de tenant acota la búsqueda). De baja incluida: retirar
        // `data_processing` la da de baja, pero la clienta sigue viéndola.
        var customer = await _customerRepository.GetProfileAsync(user.Id, cancellationToken);

        if (customer is null)
        {
            return SinFichaDeClienta<IReadOnlyList<CustomerConsentDto>>();
        }

        return Result<IReadOnlyList<CustomerConsentDto>>.Ok(
            ListaCompleta(customer.Consents.Select(CustomerMapper.ToDto).ToList()));
    }

    public async Task<Result<IReadOnlyList<CustomerConsentDto>>> SetOwnConsentAsync(
        string consentType, UpdateConsentRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await FindOwnUserAsync();

        if (user is null)
        {
            return SesiónNoVálida<IReadOnlyList<CustomerConsentDto>>();
        }

        // Sin ficha, 404 con el mensaje que le toca a la clienta: el del módulo
        // de Clientes habla de «el cliente con id N», que es lenguaje de gestión.
        if (await _customerRepository.GetByIdAsync(user.Id, cancellationToken) is null)
        {
            return SinFichaDeClienta<IReadOnlyList<CustomerConsentDto>>();
        }

        // La lógica de dar/retirar (fechas, H-47) es la del módulo de Clientes:
        // se llama, no se copia. El perfil que devuelve trae los consentimientos
        // vigentes y de él se construye la lista completa.
        var result = await _customerService.SetConsentAsync(user.Id, consentType, request, cancellationToken);

        if (!result.Success)
        {
            return Result<IReadOnlyList<CustomerConsentDto>>.Fail(
                result.ErrorCode!, result.ErrorMessage!, result.ErrorDetails);
        }

        return Result<IReadOnlyList<CustomerConsentDto>>.Ok(ListaCompleta(result.Data!.Consents));
    }

    // ── Supresión de datos (1an3ckthc96, H-71) ─────────────────────────────

    /// <summary>
    /// La cuenta del token pide la supresión de sus datos (H-71, decisión por
    /// defecto del piloto): el centro lo recibe por email y lo tramita a mano.
    /// La API no borra ni da de baja nada: la cuenta sigue activa y la ficha,
    /// en el estado en que estaba. Si el centro no tiene email de contacto,
    /// 409 GEN_CONFLICT y no se envía nada.
    /// </summary>
    public async Task<Result<AccountDeletionRequestResult>> RequestDataDeletionAsync(
        CancellationToken cancellationToken = default)
    {
        var user = await FindOwnUserAsync();

        if (user is null)
        {
            return SesiónNoVálida<AccountDeletionRequestResult>();
        }

        var organization = await _organizationRepository.GetCurrentAsync(cancellationToken);

        if (organization is null || string.IsNullOrWhiteSpace(organization.Email))
        {
            return Result<AccountDeletionRequestResult>.Fail(
                ErrorCodes.GenConflict,
                "El centro no tiene un email de contacto; pídelo directamente en el centro.");
        }

        var hasCustomerProfile =
            await _customerRepository.GetByIdAsync(user.Id, cancellationToken) is not null;
        var hasEmployeeProfile =
            await _employeeRepository.GetByIdAsync(user.Id, cancellationToken) is not null;
        var requestedAt = DateTime.UtcNow;

        await _emailService.SendAsync(
            new EmailMessage
            {
                To = organization.Email,
                Subject = "Solicitud de supresión de datos",
                Body = CuerpoSolicitudSupresion(
                    organization, user, hasCustomerProfile, hasEmployeeProfile, requestedAt),
                IsHtml = false,
            },
            cancellationToken);

        // Aviso con el Id de la cuenta, sin su email: el log no es un canal de
        // datos personales.
        _logger.LogWarning(
            "Solicitud de supresión de datos de la cuenta {AccountId} en {Centro}",
            user.Id, organization.Name);

        return Result<AccountDeletionRequestResult>.Ok(
            new AccountDeletionRequestResult { RequestedAt = requestedAt });
    }

    /// <summary>
    /// Cuerpo en español del email a la dirección de contacto del centro:
    /// identifica a la persona por sus datos de cuenta y las fichas que tiene,
    /// y recuerda el plazo legal de un mes. Nunca lleva datos de salud ni
    /// notas de la ficha de clienta.
    /// </summary>
    private static string CuerpoSolicitudSupresion(
        Organization organization, User user, bool hasCustomerProfile,
        bool hasEmployeeProfile, DateTime requestedAt) =>
        $"En {organization.Name} se ha recibido una solicitud de supresión de datos de la siguiente persona:\n\n" +
        $"Nombre: {user.FirstName} {user.LastName}\n" +
        $"Email: {user.Email ?? string.Empty}\n" +
        $"Id de la cuenta: {user.Id}\n" +
        $"¿Tiene ficha de clienta? {(hasCustomerProfile ? "Sí" : "No")}\n" +
        $"¿Tiene ficha de empleada? {(hasEmployeeProfile ? "Sí" : "No")}\n\n" +
        $"Fecha de la solicitud (UTC): {requestedAt:yyyy-MM-dd HH:mm:ss}\n\n" +
        "Según la normativa de protección de datos, disponéis de un mes para " +
        "atender la solicitud; hasta que la tramitéis, la cuenta sigue activa. " +
        "Este aviso no borra ni da de baja nada por sí solo.\n\n" +
        "ReservArte";

    /// <summary>
    /// Lista completa en el orden de <c>CustomerConsentTypes.All</c>: los
    /// consentimientos vigentes de la ficha más, de relleno, las finalidades
    /// nunca dadas (<c>isGranted: false</c> y fechas nulas).
    /// </summary>
    private static IReadOnlyList<CustomerConsentDto> ListaCompleta(
        IReadOnlyList<CustomerConsentDto> vigentes) =>
        CustomerConsentTypes.All
            .Select(type => vigentes.FirstOrDefault(c => c.ConsentType == type)
                ?? new CustomerConsentDto { ConsentType = type })
            .ToList();

    /// <summary>
    /// La cuenta del token no tiene ficha de clienta en su centro: 404, el
    /// recurso de estos endpoints es la ficha propia.
    /// </summary>
    private static Result<T> SinFichaDeClienta<T>() =>
        Result<T>.Fail(ErrorCodes.GenNotFound, "No tienes ficha de clienta en este centro.");

    /// <summary>
    /// Pasa la nueva contraseña por los validadores de política de
    /// <c>UserManager</c>, acumulando todos los errores (en .NET 10 el método
    /// de validación es protegido; la colección de validadores sigue pública).
    /// </summary>
    private async Task<IdentityResult> ValidarPoliticaPasswordAsync(User user, string password)
    {
        var result = IdentityResult.Success;
        foreach (var validator in _userManager.PasswordValidators)
        {
            var validatorResult = await validator.ValidateAsync(_userManager, user, password);
            if (!validatorResult.Succeeded)
            {
                result = IdentityResult.Failed(
                    result.Errors.Concat(validatorResult.Errors).ToArray());
            }
        }

        return result;
    }

    /// <summary>Usuario de la petición, por el `sub` del token; null si no hay o no existe en el centro.</summary>
    private async Task<User?> FindOwnUserAsync()
    {
        var userId = _currentUser.UserId;
        if (userId is null)
        {
            return null;
        }

        return await _userManager.FindByIdAsync(userId.Value.ToString());
    }

    private static AccountProfileDto ToProfileDto(
        User user, bool hasPassword, bool hasCustomerProfile) =>
        new()
        {
            Id = user.Id,
            Email = user.Email ?? string.Empty,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Phone = user.PhoneNumber,
            Rol = user.Rol,
            TwoFactorEnabled = user.TwoFactorEnabled,
            HasPassword = hasPassword,
            HasCustomerProfile = hasCustomerProfile,
        };

    /// <summary>
    /// Mensajes en español de los rechazos de la política de contraseñas de
    /// Identity, por el código que el <c>IdentityErrorDescriber</c> pone en
    /// <c>IdentityError.Code</c> (sin constantes públicas en .NET 10).
    /// </summary>
    private static readonly Dictionary<string, string> PoliticasDePassword = new()
    {
        ["PasswordTooShort"] = "La contraseña debe tener al menos 8 caracteres.",
        ["PasswordTooLong"] = "La contraseña es demasiado larga.",
        ["PasswordRequiresDigit"] = "La contraseña debe contener al menos un dígito.",
        ["PasswordRequiresLower"] = "La contraseña debe contener al menos una minúscula.",
        ["PasswordRequiresUpper"] = "La contraseña debe contener al menos una mayúscula.",
        ["PasswordRequiresNonAlphanumeric"] = "La contraseña debe contener al menos un símbolo.",
    };

    /// <summary>Detalle 400 en <c>newPassword</c> de un rechazo de la política, con el código de Identity.</summary>
    private static ApiErrorDetail DetallePoliticaPassword(IdentityError error) =>
        new()
        {
            Field = "newPassword",
            Code = error.Code,
            Message = PoliticasDePassword.TryGetValue(error.Code, out var mensaje)
                ? mensaje
                : "La nueva contraseña no cumple la política del centro.",
        };

    /// <summary>Sin usuario para el `sub` del token: AUTH_INVALID_CREDENTIALS, como MFA.</summary>
    private static Result<T> SesiónNoVálida<T>() =>
        Result<T>.Fail(ErrorCodes.AuthInvalidCredentials, "Sesión no válida.");

    /// <summary>500 GEN_INTERNAL_ERROR con aviso en el log cuando Identity no pudo guardar el cambio.</summary>
    private Result<T> FalloIdentity<T>(IdentityResult identityResult)
    {
        _logger.LogWarning(
            "No se pudo guardar el cambio del usuario {UserId}: {Errores}",
            _currentUser.UserId, string.Join("; ", identityResult.Errors.Select(e => e.Code)));

        return Result<T>.Fail(
            ErrorCodes.GenInternalError, "No se pudo completar la operación. Inténtalo de nuevo.");
    }
}
