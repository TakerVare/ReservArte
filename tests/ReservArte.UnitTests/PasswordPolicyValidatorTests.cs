using AwesomeAssertions;
using FluentValidation;
using ReservArte.Application.DTOs.Auth;
using ReservArte.Application.Validators.Auth;
using Xunit;

namespace ReservArte.UnitTests;

public class PasswordPolicyValidatorTests
{
    [Theory]
    [InlineData("Valida1!", true)]
    [InlineData("Corta1!", false)] // 7 caracteres
    [InlineData("sinmayuscula1!", false)]
    [InlineData("SINMINUSCULA1!", false)]
    [InlineData("SinDigito!!", false)]
    [InlineData("SinSimbolo11", false)]
    [InlineData("", false)]
    public void El_restablecimiento_aplica_la_politica(string password, bool valid)
    {
        var validator = new ResetPasswordRequestValidator();
        var request = new ResetPasswordRequest
        {
            Email = "test@example.com",
            Token = "token123",
            NewPassword = password
        };

        var result = validator.Validate(request);
        result.IsValid.Should().Be(valid);
    }

    [Theory]
    [InlineData("Valida1!", true)]
    [InlineData("Corta1!", false)] // 7 caracteres
    [InlineData("sinmayuscula1!", false)]
    [InlineData("SINMINUSCULA1!", false)]
    [InlineData("SinDigito!!", false)]
    [InlineData("SinSimbolo11", false)]
    [InlineData("", false)]
    public void La_invitacion_aplica_la_politica(string password, bool valid)
    {
        var validator = new SetPasswordRequestValidator();
        var request = new SetPasswordRequest
        {
            Email = "test@example.com",
            Token = "token123",
            NewPassword = password
        };

        var result = validator.Validate(request);
        result.IsValid.Should().Be(valid);
    }

    [Fact]
    public void El_restablecimiento_exige_token()
    {
        var validator = new ResetPasswordRequestValidator();
        var request = new ResetPasswordRequest
        {
            Email = "test@example.com",
            Token = "", // Vacío
            NewPassword = "Valida1!"
        };

        var result = validator.Validate(request);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle()
            .Which.PropertyName.Should().Be(nameof(ResetPasswordRequest.Token));
    }

    [Fact]
    public void La_invitacion_exige_token()
    {
        var validator = new SetPasswordRequestValidator();
        var request = new SetPasswordRequest
        {
            Email = "test@example.com",
            Token = "", // Vacío
            NewPassword = "Valida1!"
        };

        var result = validator.Validate(request);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle()
            .Which.PropertyName.Should().Be(nameof(SetPasswordRequest.Token));
    }
}
