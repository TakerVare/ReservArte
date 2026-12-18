using FluentValidation;
using ReservArte.Application.DTOs.Account;

namespace ReservArte.Application.Validators.Account;

/// <summary>
/// Validación de entrada de la edición del perfil propio. Mismas reglas de
/// nombre y teléfono que Clientes; el email no llega en el cuerpo.
/// </summary>
public class UpdateAccountProfileRequestValidator : AbstractValidator<UpdateAccountProfileRequest>
{
    public UpdateAccountProfileRequestValidator()
    {
        RuleFor(x => x.FirstName)
            .NotEmpty().WithMessage("El nombre es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre no puede superar los 100 caracteres.");

        RuleFor(x => x.LastName)
            .NotEmpty().WithMessage("Los apellidos son obligatorios.")
            .MaximumLength(100).WithMessage("Los apellidos no pueden superar los 100 caracteres.");

        RuleFor(x => x.Phone)
            .MaximumLength(20).WithMessage("El teléfono no puede superar los 20 caracteres.")
            .Matches(@"^[+0-9\s().-]+$")
                .WithMessage("El teléfono solo puede contener dígitos y los signos + ( ) . -")
            .When(x => !string.IsNullOrWhiteSpace(x.Phone));
    }
}
