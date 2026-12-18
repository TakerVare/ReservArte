using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using ReservArte.Application.Common;
using ReservArte.Application.DTOs.Auth;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Options;
using ReservArte.Infrastructure.Persistence;
using ReservArte.Infrastructure.Services;
using ReservArte.Shared.Api;
using Xunit;

namespace ReservArte.UnitTests;

/// <summary>
/// Canjear la invitación (<c>set-password</c>) es atómico: contraseña y sello
/// de seguridad van en una transacción y, si el sello falla, la invitación no
/// se da por buena (el fallo deshace la contraseña y el enlace se puede
/// reintentar).
/// </summary>
public class SetPasswordAtomicityTests
{
    private static readonly Guid OrgA = new("AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE");

    [Fact]
    public async Task Si_no_se_puede_renovar_el_sello_la_invitacion_no_se_da_por_buena()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        using var context = new AppDbContext(options);

        var user = new User { Id = 7, OrganizationId = OrgA, Email = "lucia@correo.com", UserName = "lucia@correo.com" };

        var users = new Mock<UserManager<User>>(
            Mock.Of<IUserStore<User>>(), null!, null!, null!, null!, null!, null!, null!, null!);
        users.Setup(u => u.FindByEmailAsync(user.Email!)).ReturnsAsync(user);
        users.Setup(u => u.HasPasswordAsync(user)).ReturnsAsync(false);
        users.Setup(u => u.VerifyUserTokenAsync(
                user, InvitationTokenDefaults.ProviderName, InvitationTokenDefaults.Purpose, "token"))
            .ReturnsAsync(true);
        users.Setup(u => u.AddPasswordAsync(user, "Clave-segura-1")).ReturnsAsync(IdentityResult.Success);
        users.Setup(u => u.UpdateSecurityStampAsync(user))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Code = "ConcurrencyFailure" }));

        var unitOfWork = new FakeUnitOfWork();

        var auth = new AuthService(
            users.Object,
            Mock.Of<IJwtTokenService>(),
            context,
            Options.Create(new JwtOptions { RefreshTokenDays = 30 }),
            Mock.Of<ICaptchaService>(),
            Options.Create(new LegalDocumentsOptions { TermsVersion = "1.0", PrivacyVersion = "1.0" }),
            Mock.Of<IEmailService>(),
            Options.Create(new AppOptions { FrontendBaseUrl = "http://localhost:3000" }),
            unitOfWork,
            NullLogger<AuthService>.Instance);

        var result = await auth.SetPasswordAsync(
            new SetPasswordRequest { Email = user.Email!, Token = "token", NewPassword = "Clave-segura-1" },
            OrgA);

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.GenInternalError);
        unitOfWork.RolledBack.Should().BeTrue();
        unitOfWork.Committed.Should().BeFalse();
    }
}
