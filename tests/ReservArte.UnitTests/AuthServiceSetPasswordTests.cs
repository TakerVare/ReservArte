using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using ReservArte.Application.Common;
using ReservArte.Application.DTOs.Auth;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Domain.Interfaces;
using ReservArte.Infrastructure.Options;
using ReservArte.Infrastructure.Persistence;
using ReservArte.Infrastructure.Services;
using ReservArte.Shared.Api;
using Xunit;

namespace ReservArte.UnitTests;

/// <summary>
/// Canje de la invitación <c>set-password</c> con un <c>UserManager</c> simulado:
/// el resultado de renovar el sello de seguridad no se ignora.
/// </summary>
public class AuthServiceSetPasswordTests
{
    [Fact]
    public async Task Si_no_se_puede_renovar_el_sello_la_invitacion_no_se_da_por_buena()
    {
        var organizationId = Guid.NewGuid();
        var user = new User { Id = 1, OrganizationId = organizationId, Email = "lucia@correo.com" };

        var users = new Mock<UserManager<User>>(
            Mock.Of<IUserStore<User>>(), null!, null!, null!, null!, null!, null!, null!, null!);
        users.Setup(u => u.FindByEmailAsync(It.IsAny<string>())).ReturnsAsync(user);
        users.Setup(u => u.HasPasswordAsync(user)).ReturnsAsync(false);
        users.Setup(u => u.VerifyUserTokenAsync(
                user, InvitationTokenDefaults.ProviderName, InvitationTokenDefaults.Purpose, It.IsAny<string>()))
            .ReturnsAsync(true);
        users.Setup(u => u.AddPasswordAsync(user, It.IsAny<string>())).ReturnsAsync(IdentityResult.Success);
        users.Setup(u => u.UpdateSecurityStampAsync(user))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Code = "ConcurrencyFailure" }));

        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        var auth = new AuthService(
            users.Object,
            Mock.Of<IJwtTokenService>(),
            null!,
            Options.Create(new JwtOptions()),
            Mock.Of<ICaptchaService>(),
            Options.Create(new LegalDocumentsOptions()),
            Mock.Of<IEmailService>(),
            Options.Create(new AppOptions()),
            unitOfWork.Object,
            NullLogger<AuthService>.Instance);

        var result = await auth.SetPasswordAsync(
            new SetPasswordRequest { Email = "lucia@correo.com", Token = "token", NewPassword = "Clave-Segura-123" },
            organizationId);

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.GenInternalError);
        users.Verify(u => u.UpdateSecurityStampAsync(user), Times.Once);
    }
}
