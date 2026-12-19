using FluentValidation;
using ReservArte.Application.DTOs.Account;

namespace ReservArte.Application.Validators.Account;

/// <summary>
/// Validación de entrada del cambio de la contraseña propia (1an3ckthc94):
/// los dos campos obligatorios. La fuerza de la nueva la comprueba la
/// política de Identity en el servicio (400 en <c>newPassword</c>).
/// </summary>
public class ChangeAccountPasswordRequestValidator : AbstractValidator<ChangeAccountPasswordRequest>
{
    public ChangeAccountPasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword)
            .NotEmpty().WithMessage("La contraseña actual es obligatoria.");

        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage("La nueva contraseña es obligatoria.");
    }
}
