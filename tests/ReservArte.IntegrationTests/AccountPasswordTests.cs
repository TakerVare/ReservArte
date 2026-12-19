using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Persistence;
using ReservArte.IntegrationTests.Infrastructure;
using ReservArte.Shared.Api;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Cambio de la contraseña propia (1an3ckthc94, H-71): <c>POST /api/v1/account/change-password</c>.
/// Los errores de negocio nunca son 401 (la SPA cerraría la sesión). Con éxito se revocan todos
/// los refresh tokens vigentes de la cuenta (cierra las demás sesiones) y la respuesta fija uno
/// nuevo en la cookie <c>ra_refresh</c>, para que este dispositivo siga dentro: la cookie va
/// acotada a <c>/api/v1/auth</c> y el navegador no la manda a este endpoint.
/// </summary>
[Collection(ApiCollection.Name)]
public class AccountPasswordTests(ApiFactory factory)
{
    private const string ChangePassword = "/api/v1/account/change-password";
    private const string OldPassword = "Clave-Antigua-123!";
    private const string NewPassword = "Clave-Nueva-456!";

    private sealed record Account(Guid Org, int UserId, string Email, string Token);

    private async Task<Account> AccountAsync(bool withPassword = true, Guid? inOrganization = null)
    {
        var org = inOrganization ?? await factory.CreateOrganizationAsync();
        var customer = await factory.CreateCustomerAsync(org);
        if (withPassword)
        {
            await using var scope = factory.CreateTenantScope(org);
            var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            var user = (await users.FindByIdAsync(customer.Id.ToString()))!;
            (await users.AddPasswordAsync(user, OldPassword)).Succeeded.Should().BeTrue();
        }

        return new Account(org, customer.Id, customer.Email, await factory.TokenForAsync(org, customer.Id));
    }

    private Task<ApiResult> Change(Account account, string current, string next) =>
        factory.SendAsync(HttpMethod.Post, ChangePassword, account.Org, account.Token,
            new { currentPassword = current, newPassword = next });

    private Task<ApiResult> Login(Account account, string password) =>
        factory.SendAsync(HttpMethod.Post, "/api/v1/auth/login", account.Org, token: null,
            new { email = account.Email, password });

    private static IEnumerable<JsonElement> Details(ApiResult result) =>
        result.Body.GetProperty("error").GetProperty("details").EnumerateArray();

    private static string? RefreshCookie(ApiResult result) =>
        result.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.Where(v => v.StartsWith("ra_refresh=", StringComparison.Ordinal))
                .Select(v => Uri.UnescapeDataString(v.Split(';')[0]["ra_refresh=".Length..]))
                .SingleOrDefault()
            : null;

    private async Task<string> StoredRefreshTokenAsync(Account account)
    {
        await using var scope = factory.CreateTenantScope(account.Org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var token = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = account.UserId,
            Token = token,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
        });
        await db.SaveChangesAsync();
        return token;
    }

    private async Task<bool?> IsRevokedAsync(Account account, string token)
    {
        await using var scope = factory.CreateTenantScope(account.Org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await db.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(t => t.Token == token))?.IsRevoked;
    }

    /// <summary>Renovación como la hace el navegador: cookie y cabecera anti-CSRF.</summary>
    private async Task<HttpStatusCode> RefreshWithCookie(Account account, string token)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh-token");
        request.Headers.Add("X-Organization-Id", account.Org.ToString());
        request.Headers.Add("X-Requested-With", "ReservArte");
        request.Headers.Add("Cookie", $"ra_refresh={Uri.EscapeDataString(token)}");
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    [Fact]
    public async Task Sin_token_da_401()
    {
        var result = await factory.SendAsync(HttpMethod.Post, ChangePassword, TestData.OrgA, token: null,
            new { currentPassword = OldPassword, newPassword = NewPassword });

        result.Status.Should().Be(HttpStatusCode.Unauthorized);
        result.ShouldBeEnvelope(success: false);
    }

    [Fact]
    public async Task Con_la_actual_correcta_cambia_y_se_entra_con_la_nueva()
    {
        var account = await AccountAsync();

        var result = await Change(account, OldPassword, NewPassword);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Data.GetProperty("changed").GetBoolean().Should().BeTrue();
        (await Login(account, NewPassword)).Status.Should().Be(HttpStatusCode.OK);
        (await Login(account, OldPassword)).Status.Should().NotBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task La_actual_incorrecta_da_400_en_su_campo_nunca_401_y_no_cambia_nada()
    {
        var account = await AccountAsync();
        var other = await StoredRefreshTokenAsync(account);

        var result = await Change(account, "No-Es-La-Clave-1!", NewPassword);

        result.Status.Should().Be(HttpStatusCode.BadRequest);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.GenValidationFailed);
        var detail = Details(result).Single();
        detail.GetProperty("field").GetString().Should().Be("currentPassword");
        detail.GetProperty("code").GetString().Should().Be("InvalidCurrentPassword");
        RefreshCookie(result).Should().BeNull();
        (await IsRevokedAsync(account, other)).Should().BeFalse();
        (await Login(account, OldPassword)).Status.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Una_nueva_que_no_cumple_la_politica_da_400_en_newPassword()
    {
        var account = await AccountAsync();

        var result = await Change(account, OldPassword, "corta");

        result.Status.Should().Be(HttpStatusCode.BadRequest);
        result.ErrorCode.Should().Be(ErrorCodes.GenValidationFailed);
        Details(result).Select(d => d.GetProperty("field").GetString()).Should().OnlyContain(f => f == "newPassword");
        (await Login(account, OldPassword)).Status.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("", NewPassword, "currentPassword")]
    [InlineData(OldPassword, "", "newPassword")]
    public async Task Los_dos_campos_son_obligatorios(string current, string next, string field)
    {
        var account = await AccountAsync();

        var result = await Change(account, current, next);

        result.Status.Should().Be(HttpStatusCode.BadRequest);
        result.ErrorCode.Should().Be(ErrorCodes.GenValidationFailed);
        Details(result).Select(d => d.GetProperty("field").GetString()).Should().Contain(field);
    }

    [Fact]
    public async Task Una_cuenta_sin_contrasena_da_409_AUTH_PASSWORD_NOT_SET()
    {
        var account = await AccountAsync(withPassword: false);

        var result = await Change(account, "Lo-Que-Sea-1!", NewPassword);

        result.Status.Should().Be(HttpStatusCode.Conflict);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be("AUTH_PASSWORD_NOT_SET");
    }

    [Fact]
    public async Task Cierra_las_demas_sesiones_y_deja_viva_la_de_este_dispositivo_con_una_cookie_nueva()
    {
        var account = await AccountAsync();
        var otherDevice = await StoredRefreshTokenAsync(account);
        var thisDevice = await StoredRefreshTokenAsync(account);

        var result = await Change(account, OldPassword, NewPassword);

        result.Status.Should().Be(HttpStatusCode.OK);
        (await IsRevokedAsync(account, otherDevice)).Should().BeTrue();
        (await IsRevokedAsync(account, thisDevice)).Should().BeTrue();

        var fresh = RefreshCookie(result);
        fresh.Should().NotBeNullOrEmpty();
        fresh.Should().NotBe(otherDevice).And.NotBe(thisDevice);
        (await IsRevokedAsync(account, fresh!)).Should().BeFalse();

        var setCookie = result.Headers.GetValues("Set-Cookie").Single(v => v.StartsWith("ra_refresh=", StringComparison.Ordinal));
        setCookie.Should().Contain("path=/api/v1/auth").And.Contain("httponly");

        (await RefreshWithCookie(account, fresh!)).Should().Be(HttpStatusCode.OK);
        (await RefreshWithCookie(account, otherDevice)).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task No_toca_las_sesiones_de_otra_cuenta_del_mismo_centro()
    {
        var account = await AccountAsync();
        var someoneElse = await AccountAsync(inOrganization: account.Org);
        var theirs = await StoredRefreshTokenAsync(someoneElse);

        (await Change(account, OldPassword, NewPassword)).Status.Should().Be(HttpStatusCode.OK);

        (await IsRevokedAsync(someoneElse, theirs)).Should().BeFalse();
    }

    [Fact]
    public async Task Pasado_el_limite_de_intentos_da_429_con_envelope()
    {
        var account = await AccountAsync();
        await using var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:LoginPerHour", "2"));

        var statuses = new List<HttpStatusCode>();
        ApiResult last = null!;
        for (var i = 0; i < 3; i++)
        {
            last = await limited.SendAsync(HttpMethod.Post, ChangePassword, account.Org, account.Token,
                new { currentPassword = "Clave-Incorrecta-789!", newPassword = NewPassword });
            statuses.Add(last.Status);
        }

        statuses.Take(2).Should().NotContain(HttpStatusCode.TooManyRequests);
        last.Status.Should().Be(HttpStatusCode.TooManyRequests);
        last.ShouldBeEnvelope(success: false);
        last.ErrorCode.Should().Be(ErrorCodes.GenRateLimited);
    }

    [Fact]
    public async Task El_codigo_nuevo_esta_en_el_catalogo_con_status_409()
    {
        ErrorCodes.AuthPasswordNotSet.Should().Be("AUTH_PASSWORD_NOT_SET");
        ErrorStatusCodes.For(ErrorCodes.AuthPasswordNotSet).Should().Be((int)HttpStatusCode.Conflict);
    }
}
