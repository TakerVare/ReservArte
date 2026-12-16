using FluentValidation;
using ReservArte.Application.DTOs.Auth;

namespace ReservArte.Application.Validators.Auth;

public class RefreshTokenRequestValidator : AbstractValidator<RefreshTokenRequest>
{
    public RefreshTokenRequestValidator()
    {
        // El token puede llegar por la cookie ra_refresh (H-64, D-17), así que el
        // cuerpo ya no lo exige; solo se acota su longitud si viene en él.
        RuleFor(x => x.RefreshToken)
            .MaximumLength(512).WithMessage("El refresh token no puede superar los 512 caracteres.");
    }
}
