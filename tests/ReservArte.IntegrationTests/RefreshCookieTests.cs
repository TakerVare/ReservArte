using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Persistence;
using ReservArte.IntegrationTests.Infrastructure;
using Xunit;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Refresh token en una cookie <c>httpOnly</c> (`1an3cktg5zd`, H-64, primer paso de la 6.1): login,
/// registro, <c>mfa/verify</c> y <c>refresh-token</c> fijan <c>ra_refresh</c> con
/// <c>HttpOnly; SameSite=Strict; Path=/api/v1/auth</c> y la caducidad del token; el cuerpo no
/// cambia todavía. Una sola instancia propia de la API para la clase: el límite de login (10/h) es
/// de toda la batería y cada variante abre vigilantes inotify. Tests de aceptación escritos por
/// Claude (H-69): el implementador no los modifica.
/// </summary>
[Collection(ApiCollection.Name)]
public class RefreshCookieTests(ApiFactory factory)
{
    private const string Auth = "/api/v1/auth";
    private const string Password = "Clave-Pruebas-123!";

    private static WebApplicationFactory<Program>? _api;

    private WebApplicationFactory<Program> Api => _api ??= factory.WithWebHostBuilder(_ => { });

    private sealed record Account(Guid Org, string Email, string? AuthenticatorKey);

    private async Task<Account> AccountAsync(bool twoFactor = false)
    {
        var org = await factory.CreateOrganizationAsync();
        var employee = await factory.CreateEmployeeAsync(org, Roles.Admin);
        await using var scope = factory.CreateTenantScope(org);
        var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var user = (await users.FindByIdAsync(employee.Id.ToString()))!;
        (await users.AddPasswordAsync(user, Password)).Succeeded.Should().BeTrue();
        string? key = null;
        if (twoFactor)
        {
            await users.ResetAuthenticatorKeyAsync(user);
            key = await users.GetAuthenticatorKeyAsync(user);
            (await users.SetTwoFactorEnabledAsync(user, true)).Succeeded.Should().BeTrue();
        }

        return new Account(org, user.Email!, key);
    }

    private Task<ApiResult> Login(Account account, string password = Password) =>
        Api.SendAsync(HttpMethod.Post, $"{Auth}/login", account.Org, token: null, new { email = account.Email, password });

    /// <summary>La cabecera <c>Set-Cookie</c> de <c>ra_refresh</c>, o null si no la hay.</summary>
    private static string? RefreshCookie(ApiResult result) =>
        result.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.SingleOrDefault(v => v.StartsWith("ra_refresh=", StringComparison.Ordinal))
            : null;

    /// <summary>Valor de la cookie ya descodificado: ASP.NET la escribe codificada como URL.</summary>
    private static string CookieValue(string setCookie) => Uri.UnescapeDataString(setCookie.Split(';')[0]["ra_refresh=".Length..]);

    private static IReadOnlyList<string> Attributes(string setCookie) =>
        setCookie.Split(';').Skip(1).Select(a => a.Trim().ToLowerInvariant()).ToList();

    private static DateTimeOffset Expires(string setCookie) =>
        DateTimeOffset.Parse(
            Attributes(setCookie).Single(a => a.StartsWith("expires=", StringComparison.Ordinal))["expires=".Length..],
            CultureInfo.InvariantCulture);

    private async Task<DateTime> StoredExpiryAsync(Guid org, string refreshToken)
    {
        await using var scope = factory.CreateTenantScope(org);
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().RefreshTokens
            .Where(t => t.Token == refreshToken).Select(t => t.ExpiresAt).SingleAsync();
    }

    /// <summary>TOTP de RFC 6238 (SHA-1, 30 s, 6 cifras), como el proveedor de Identity.</summary>
    private static string Totp(string base32Key)
    {
        var key = FromBase32(base32Key);
        var counter = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
        var bytes = BitConverter.GetBytes(counter);
        if (BitConverter.IsLittleEndian)
        {
            Array.Reverse(bytes);
        }

        var hash = HMACSHA1.HashData(key, bytes);
        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (binary % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    private static byte[] FromBase32(string input)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bits = string.Concat(input.TrimEnd('=').ToUpperInvariant()
            .Select(c => Convert.ToString(alphabet.IndexOf(c), 2).PadLeft(5, '0')));
        return Enumerable.Range(0, bits.Length / 8).Select(i => Convert.ToByte(bits.Substring(i * 8, 8), 2)).ToArray();
    }

    // ── Login ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task El_login_fija_la_cookie_httpOnly_con_path_de_auth()
    {
        var account = await AccountAsync();

        var result = await Login(account);

        result.Status.Should().Be(HttpStatusCode.OK);
        var refresh = result.Data.GetProperty("refreshToken").GetString()!;
        refresh.Should().NotBeNullOrEmpty("el cuerpo no cambia todavía");
        result.Data.TryGetProperty("refreshTokenExpiresAt", out _).Should().BeFalse("la caducidad no entra en el contrato");

        var cookie = RefreshCookie(result);
        cookie.Should().NotBeNull();
        CookieValue(cookie!).Should().Be(refresh);
        Attributes(cookie!).Should().Contain(["httponly", "samesite=strict", "path=/api/v1/auth"]);
        Attributes(cookie!).Should().NotContain("secure", "en Development la API va por HTTP");
        Expires(cookie!).UtcDateTime.Should().BeCloseTo(await StoredExpiryAsync(account.Org, refresh), TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task Un_login_fallido_no_fija_la_cookie()
    {
        var account = await AccountAsync();

        var result = await Login(account, "Otra-Clave-999!");

        result.Status.Should().Be(HttpStatusCode.Unauthorized);
        RefreshCookie(result).Should().BeNull();
    }

    // ── 2FA ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Un_login_con_2FA_pendiente_no_fija_la_cookie()
    {
        var account = await AccountAsync(twoFactor: true);

        var result = await Login(account);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.Data.GetProperty("mfaRequired").GetBoolean().Should().BeTrue();
        RefreshCookie(result).Should().BeNull();
    }

    [Fact]
    public async Task El_mfa_verify_fija_la_cookie()
    {
        var account = await AccountAsync(twoFactor: true);
        var ticket = (await Login(account)).Data.GetProperty("mfaTicket").GetString();

        var result = await Api.SendAsync(HttpMethod.Post, $"{Auth}/mfa/verify", account.Org, token: null,
            new { mfaTicket = ticket, code = Totp(account.AuthenticatorKey!) });

        result.Status.Should().Be(HttpStatusCode.OK);
        var cookie = RefreshCookie(result);
        cookie.Should().NotBeNull();
        CookieValue(cookie!).Should().Be(result.Data.GetProperty("refreshToken").GetString());
        Attributes(cookie!).Should().Contain(["httponly", "samesite=strict", "path=/api/v1/auth"]);
    }

    // ── Registro y refresh ────────────────────────────────────────────────

    [Fact]
    public async Task El_registro_fija_la_cookie()
    {
        var result = await Api.SendAsync(HttpMethod.Post, $"{Auth}/register", TestData.OrgA, token: null, new
        {
            email = TestData.UniqueEmail("cookie"),
            password = Password,
            firstName = "Cookie",
            lastName = "Prueba",
            acceptedTerms = true,
            acceptedPrivacy = true,
            acceptedTermsVersion = "1.0",
            acceptedPrivacyVersion = "1.0",
            acceptedDataProcessing = true,
        });

        result.Status.Should().Be(HttpStatusCode.OK);
        var cookie = RefreshCookie(result);
        cookie.Should().NotBeNull();
        CookieValue(cookie!).Should().Be(result.Data.GetProperty("refreshToken").GetString());
    }

    [Fact]
    public async Task El_refresh_fija_la_cookie_nueva()
    {
        var account = await AccountAsync();
        var first = (await Login(account)).Data.GetProperty("refreshToken").GetString()!;

        var result = await Api.SendAsync(HttpMethod.Post, $"{Auth}/refresh-token", account.Org, token: null,
            new { refreshToken = first });

        result.Status.Should().Be(HttpStatusCode.OK);
        var renewed = result.Data.GetProperty("refreshToken").GetString()!;
        renewed.Should().NotBe(first);
        var cookie = RefreshCookie(result);
        cookie.Should().NotBeNull();
        CookieValue(cookie!).Should().Be(renewed);
        Attributes(cookie!).Should().Contain(["httponly", "samesite=strict", "path=/api/v1/auth"]);
        Expires(cookie!).UtcDateTime.Should().BeCloseTo(await StoredExpiryAsync(account.Org, renewed), TimeSpan.FromSeconds(2));
    }
}
