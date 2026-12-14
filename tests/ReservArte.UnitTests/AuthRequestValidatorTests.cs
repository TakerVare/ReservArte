using AwesomeAssertions;
using ReservArte.Application.DTOs.Auth;
using ReservArte.Application.Validators.Auth;
using Xunit;

namespace ReservArte.UnitTests;

public class AuthRequestValidatorTests
{
    [Theory]
    [InlineData("user@example.com", "password123", true)]
    [InlineData("", "password123", false)]
    [InlineData("no-es-un-email", "password123", false)]
    [InlineData("user@example.com", "", false)]
    public void El_login_exige_email_con_formato_y_contrasena(string email, string password, bool valid)
    {
        new LoginRequestValidator()
            .Validate(new LoginRequest { Email = email, Password = password })
            .IsValid.Should().Be(valid);
    }

    [Fact]
    public void El_login_no_exige_captcha()
    {
        new LoginRequestValidator()
            .Validate(new LoginRequest { Email = "user@example.com", Password = "password123", Captcha = null })
            .IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("ticket123", "123456", true)]
    [InlineData("", "123456", false)]
    [InlineData("ticket123", "", false)]
    [InlineData("", "", false)]
    public void La_verificacion_2FA_exige_ticket_y_codigo(string ticket, string code, bool valid)
    {
        new MfaVerifyRequestValidator()
            .Validate(new MfaVerifyRequest { MfaTicket = ticket, Code = code })
            .IsValid.Should().Be(valid);
    }
}
