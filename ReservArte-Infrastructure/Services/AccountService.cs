using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using ReservArte.Application.Common;
using ReservArte.Application.DTOs.Account;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Domain.Interfaces;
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
/// </summary>
public class AccountService : IAccountService
{
    private readonly ICustomerRepository _customerRepository;
    private readonly IEmployeeRepository _employeeRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly UserManager<User> _userManager;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<AccountService> _logger;

    public AccountService(
        ICustomerRepository customerRepository,
        IEmployeeRepository employeeRepository,
        IUnitOfWork unitOfWork,
        UserManager<User> userManager,
        ICurrentUserService currentUser,
        ILogger<AccountService> logger)
    {
        _customerRepository = customerRepository;
        _employeeRepository = employeeRepository;
        _unitOfWork = unitOfWork;
        _userManager = userManager;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result<AccountProfileDto>> GetOwnProfileAsync(
        CancellationToken cancellationToken = default)
    {
        var user = await FindOwnUserAsync();

        if (user is null)
        {
            return SesiónNoVálida();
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
            return SesiónNoVálida();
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
                return IdentityFailure(identityResult);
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

    /// <summary>Sin usuario para el `sub` del token: AUTH_INVALID_CREDENTIALS, como MFA.</summary>
    private static Result<AccountProfileDto> SesiónNoVálida() =>
        Result<AccountProfileDto>.Fail(
            ErrorCodes.AuthInvalidCredentials, "Sesión no válida.");

    /// <summary>500 GEN_INTERNAL_ERROR con aviso en el log cuando Identity no pudo guardar el cambio.</summary>
    private Result<AccountProfileDto> IdentityFailure(IdentityResult identityResult)
    {
        _logger.LogWarning(
            "No se pudo guardar la edición del perfil del usuario {UserId}: {Errores}",
            _currentUser.UserId, string.Join("; ", identityResult.Errors.Select(e => e.Code)));

        return Result<AccountProfileDto>.Fail(
            ErrorCodes.GenInternalError, "No se pudo completar la operación. Inténtalo de nuevo.");
    }
}
