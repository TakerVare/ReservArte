using FluentValidation;
using ReservArte.Application.DTOs.Organizations;
using ReservArte.Domain.Entities;

namespace ReservArte.Application.Validators.Organizations;

/// <summary>
/// Validación de la edición de la configuración de WhatsApp del centro (H-51).
/// </summary>
public class UpdateWhatsAppSettingsRequestValidator : AbstractValidator<UpdateWhatsAppSettingsRequest>
{
    public UpdateWhatsAppSettingsRequestValidator()
    {
        // El proveedor tiene que estar en el catálogo del dominio.
        RuleFor(x => x.Provider)
            .NotEmpty().WithMessage("El proveedor es obligatorio.")
            .Must(provider => WhatsAppProviders.All.Contains(provider))
                .WithMessage("El proveedor no es válido.");

        // WAHA exige sesión y aceptación del riesgo.
        RuleFor(x => x.WahaSession)
            .NotEmpty().When(x => x.Provider == WhatsAppProviders.Waha)
            .WithMessage("La sesión de WAHA es obligatoria con este proveedor.");

        RuleFor(x => x)
            .Custom((request, context) =>
            {
                if (request.Provider == WhatsAppProviders.Waha && !request.AcceptWahaRisk)
                {
                    context.AddFailure(nameof(request.AcceptWahaRisk), "Debes aceptar el aviso de riesgo de WAHA.");
                }
            });

        // Meta exige PhoneNumberId con solo dígitos.
        RuleFor(x => x.MetaPhoneNumberId)
            .NotEmpty().When(x => x.Provider == WhatsAppProviders.Meta)
            .WithMessage("El identificador del número de Meta es obligatorio con este proveedor.")
            .Must(id => id != null && id.All(char.IsDigit))
                .When(x => x.Provider == WhatsAppProviders.Meta && !string.IsNullOrWhiteSpace(x.MetaPhoneNumberId))
                .WithMessage("El identificador del número de Meta solo puede contener dígitos.");
    }
}
