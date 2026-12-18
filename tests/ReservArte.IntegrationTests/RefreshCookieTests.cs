using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Persistence;
using ReservArte.IntegrationTests.Infrastructure;
using Xunit;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Refresh token en una cookie <c>httpOnly</c> (`1an3cktg5zd`, H-64, primer paso de la 6.1): login,
/// registro, <c>mfa/verify</c> y <c>refresh-token</c> fijan <c>ra_refresh</c> con
/// <c>HttpOnly; SameSite=Strict; Path=/api/v1/auth</c> y la caducidad del token. <c>refresh-token</c>
/// lee la cookie y exige <c>X-Requested-With: ReservArte</c> (`1an3cktg5ze`); si falla, borra la
/// cookie. Desde `1an3cktg5zk` el refresh token solo viaja en la cookie: ni en el JSON de respuesta
/// ni en el cuerpo de <c>refresh-token</c>, y el callback OAuth fija la cookie y redirige sin tokens
/// en la URL. <c>logout</c> revoca el
/// token de la cookie y la borra, con la misma cabecera, y es idempotente (`1an3cktg5zf`). Una sola instancia propia de la API para la clase: el límite de login (10/h) es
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

    private sealed record Account(Guid Org, int UserId, string Email, string? AuthenticatorKey);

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

        return new Account(org, user.Id, user.Email!, key);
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

    /// <summary>
    /// Refresh token guardado directamente en la base, sin pasar por el login (su límite es de
    /// 10 por hora en esta instancia).
    /// </summary>
    private async Task<string> StoredRefreshTokenAsync(Account account, bool revoked = false, bool expired = false)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        await using var scope = factory.CreateTenantScope(account.Org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = account.UserId,
            Token = token,
            CreatedAt = DateTime.UtcNow.AddMinutes(-5),
            ExpiresAt = expired ? DateTime.UtcNow.AddMinutes(-1) : DateTime.UtcNow.AddDays(30),
            IsRevoked = revoked,
        });
        await db.SaveChangesAsync();
        return token;
    }

    private async Task<bool> IsRevokedAsync(Account account, string token)
    {
        await using var scope = factory.CreateTenantScope(account.Org);
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().RefreshTokens
            .Where(t => t.Token == token).Select(t => t.IsRevoked).SingleAsync();
    }

    /// <summary>
    /// POST a <paramref name="path"/> como lo haría el navegador: con la cookie <c>ra_refresh</c>
    /// (si se da), la cabecera anti-CSRF (si se da) y sin cuerpo salvo que se pase uno.
    /// </summary>
    private async Task<ApiResult> PostWithCookie(
        string path, Guid org, string? cookieToken, string? csrfHeader = "ReservArte", object? body = null)
    {
        using var client = Api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("X-Organization-Id", org.ToString());
        if (cookieToken is not null)
        {
            request.Headers.Add("Cookie", $"ra_refresh={Uri.EscapeDataString(cookieToken)}");
        }

        if (csrfHeader is not null)
        {
            request.Headers.Add("X-Requested-With", csrfHeader);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        using var response = await client.SendAsync(request);
        var raw = await response.Content.ReadAsStringAsync();
        var json = string.IsNullOrWhiteSpace(raw) ? default : JsonDocument.Parse(raw).RootElement.Clone();
        return new ApiResult(response.StatusCode, json, response.Headers);
    }

    private Task<ApiResult> RefreshWithCookie(Guid org, string? cookieToken, string? csrfHeader = "ReservArte", object? body = null) =>
        PostWithCookie($"{Auth}/refresh-token", org, cookieToken, csrfHeader, body);

    /// <summary>Una <c>Set-Cookie</c> que borra la cookie: valor vacío y caducada.</summary>
    private static bool IsDeletion(string? setCookie) =>
        setCookie is not null
        && CookieValue(setCookie).Length == 0
        && Expires(setCookie) < DateTimeOffset.UtcNow
        && Attributes(setCookie).Contains("path=/api/v1/auth");

    // ── Login ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task El_login_fija_la_cookie_httpOnly_con_path_de_auth()
    {
        var account = await AccountAsync();

        var result = await Login(account);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.Data.GetProperty("accessToken").GetString().Should().NotBeNullOrEmpty();
        result.Data.TryGetProperty("refreshToken", out _).Should().BeFalse("solo viaja en la cookie (1an3cktg5zk)");
        result.Data.TryGetProperty("refreshTokenExpiresAt", out _).Should().BeFalse("la caducidad no entra en el contrato");

        var cookie = RefreshCookie(result);
        cookie.Should().NotBeNull();
        var refresh = CookieValue(cookie!);
        refresh.Should().NotBeNullOrEmpty();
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
        result.Data.TryGetProperty("refreshToken", out _).Should().BeFalse();
        var cookie = RefreshCookie(result);
        cookie.Should().NotBeNull();
        Attributes(cookie!).Should().Contain(["httponly", "samesite=strict", "path=/api/v1/auth"]);
        (await RefreshWithCookie(account.Org, CookieValue(cookie!))).Status.Should().Be(HttpStatusCode.OK, "es el token de la sesión");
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
        result.Data.TryGetProperty("refreshToken", out _).Should().BeFalse();
        var cookie = RefreshCookie(result);
        cookie.Should().NotBeNull();
        (await RefreshWithCookie(TestData.OrgA, CookieValue(cookie!))).Status.Should().Be(HttpStatusCode.OK, "es el token de la sesión");
    }

    [Fact]
    public async Task El_refresh_fija_la_cookie_nueva()
    {
        var account = await AccountAsync();
        var first = CookieValue(RefreshCookie(await Login(account))!);

        var result = await RefreshWithCookie(account.Org, first);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.Data.GetProperty("accessToken").GetString().Should().NotBeNullOrEmpty();
        result.Data.TryGetProperty("refreshToken", out _).Should().BeFalse();
        var cookie = RefreshCookie(result);
        cookie.Should().NotBeNull();
        var renewed = CookieValue(cookie!);
        renewed.Should().NotBe(first);
        Attributes(cookie!).Should().Contain(["httponly", "samesite=strict", "path=/api/v1/auth"]);
        Expires(cookie!).UtcDateTime.Should().BeCloseTo(await StoredExpiryAsync(account.Org, renewed), TimeSpan.FromSeconds(2));
    }

    // ── Refresh con la cookie (1an3cktg5ze) ───────────────────────────────

    [Fact]
    public async Task Con_la_cookie_y_la_cabecera_renueva_y_rota()
    {
        var account = await AccountAsync();
        var token = await StoredRefreshTokenAsync(account);

        var result = await RefreshWithCookie(account.Org, token);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        var cookie = RefreshCookie(result);
        cookie.Should().NotBeNull();
        CookieValue(cookie!).Should().NotBe(token);
        (await IsRevokedAsync(account, CookieValue(cookie!))).Should().BeFalse("la cookie nueva es el token vivo");
        (await IsRevokedAsync(account, token)).Should().BeTrue("el token usado se rota");

        var reused = await RefreshWithCookie(account.Org, token);
        reused.Status.Should().Be(HttpStatusCode.Unauthorized);
        reused.ErrorCode.Should().Be("AUTH_REFRESH_INVALID");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("XMLHttpRequest")]
    [InlineData("")]
    public async Task Con_la_cookie_y_sin_la_cabecera_da_403_y_no_rota(string? csrfHeader)
    {
        var account = await AccountAsync();
        var token = await StoredRefreshTokenAsync(account);

        var result = await RefreshWithCookie(account.Org, token, csrfHeader);

        result.Status.Should().Be(HttpStatusCode.Forbidden);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be("AUTH_CSRF_REQUIRED");
        RefreshCookie(result).Should().BeNull("no se rota ni se borra nada");
        (await IsRevokedAsync(account, token)).Should().BeFalse();
        (await RefreshWithCookie(account.Org, token)).Status.Should().Be(HttpStatusCode.OK, "el token sigue vivo");
    }

    [Theory]
    [InlineData("revocado")]
    [InlineData("caducado")]
    [InlineData("desconocido")]
    public async Task Con_una_cookie_no_valida_da_401_y_borra_la_cookie(string kind)
    {
        var account = await AccountAsync();
        var token = kind switch
        {
            "revocado" => await StoredRefreshTokenAsync(account, revoked: true),
            "caducado" => await StoredRefreshTokenAsync(account, expired: true),
            _ => Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)),
        };

        var result = await RefreshWithCookie(account.Org, token);

        result.Status.Should().Be(HttpStatusCode.Unauthorized);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be("AUTH_REFRESH_INVALID");
        IsDeletion(RefreshCookie(result)).Should().BeTrue("la cookie que no vale se borra");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Sin_cookie_da_401_y_borra_la_cookie(bool emptyBody)
    {
        var account = await AccountAsync();

        var result = await RefreshWithCookie(account.Org, cookieToken: null, body: emptyBody ? new { } : null);

        result.Status.Should().Be(HttpStatusCode.Unauthorized);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be("AUTH_REFRESH_INVALID");
        IsDeletion(RefreshCookie(result)).Should().BeTrue();
    }

    [Fact]
    public async Task La_cookie_manda_sobre_el_cuerpo()
    {
        var account = await AccountAsync();
        var fromCookie = await StoredRefreshTokenAsync(account);
        var fromBody = await StoredRefreshTokenAsync(account);

        var result = await RefreshWithCookie(account.Org, fromCookie, body: new { refreshToken = fromBody });

        result.Status.Should().Be(HttpStatusCode.OK);
        (await IsRevokedAsync(account, fromCookie)).Should().BeTrue();
        (await IsRevokedAsync(account, fromBody)).Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("ReservArte")]
    public async Task Sin_cookie_el_token_del_cuerpo_ya_no_vale(string? csrfHeader)
    {
        // Se retiró la compatibilidad con el cuerpo al pasar la SPA a la cookie (1an3cktg5zk).
        var account = await AccountAsync();
        var token = await StoredRefreshTokenAsync(account);

        var result = await RefreshWithCookie(account.Org, cookieToken: null, csrfHeader, body: new { refreshToken = token });

        result.Status.Should().Be(HttpStatusCode.Unauthorized);
        result.ErrorCode.Should().Be("AUTH_REFRESH_INVALID");
        IsDeletion(RefreshCookie(result)).Should().BeTrue();
        (await IsRevokedAsync(account, token)).Should().BeFalse("no se ha usado");
    }

    // ── Callback OAuth (1an3cktg5zk) ──────────────────────────────────────

    private const string SpaCallback = "http://localhost:3000/auth/callback";

    /// <summary>
    /// GET al callback OAuth como al volver del proveedor: con la cookie externa de Identity
    /// (<c>IdentityConstants.ExternalScheme</c>) que dejaría el handler de Google, cifrada con el
    /// mismo formato que usa la API, o sin ella si <paramref name="principal"/> es null.
    /// </summary>
    private async Task<HttpResponseMessage> CallbackAsync(Guid org, ClaimsPrincipal? principal)
    {
        using var client = Api.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{Auth}/external/callback");
        request.Headers.Add("X-Organization-Id", org.ToString());
        if (principal is not null)
        {
            var options = Api.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
                .Get(IdentityConstants.ExternalScheme);
            var properties = new AuthenticationProperties();
            properties.Items["returnUrl"] = SpaCallback;
            properties.Items["scheme"] = "Google";
            var ticket = new AuthenticationTicket(principal, properties, IdentityConstants.ExternalScheme);
            request.Headers.Add("Cookie", $"{options.Cookie.Name}={options.TicketDataFormat.Protect(ticket)}");
        }

        return await client.SendAsync(request);
    }

    private static ClaimsPrincipal GooglePrincipal(string? email) =>
        new(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.NameIdentifier, $"google-{Guid.NewGuid():N}") }
                .Concat(email is null ? [] : new[] { new Claim(ClaimTypes.Email, email) }),
            "Google"));

    private static string? RefreshCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.SingleOrDefault(v => v.StartsWith("ra_refresh=", StringComparison.Ordinal))
            : null;

    [Fact]
    public async Task El_callback_OAuth_fija_la_cookie_y_redirige_sin_tokens_en_la_URL()
    {
        var account = await AccountAsync();

        using var response = await CallbackAsync(account.Org, GooglePrincipal(account.Email));

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.OriginalString.Should().Be(SpaCallback, "sin fragmento ni query con tokens");
        var cookie = RefreshCookie(response);
        cookie.Should().NotBeNull();
        Attributes(cookie!).Should().Contain(["httponly", "samesite=strict", "path=/api/v1/auth"]);
        var token = CookieValue(cookie!);
        Expires(cookie!).UtcDateTime.Should().BeCloseTo(await StoredExpiryAsync(account.Org, token), TimeSpan.FromSeconds(2));

        // La SPA, ya en su origen, obtiene el access token con la cookie.
        var session = await RefreshWithCookie(account.Org, token);
        session.Status.Should().Be(HttpStatusCode.OK);
        session.Data.GetProperty("accessToken").GetString().Should().NotBeNullOrEmpty();
        session.Data.GetProperty("user").GetProperty("email").GetString().Should().Be(account.Email);
    }

    [Fact]
    public async Task El_callback_sin_autenticacion_externa_redirige_con_error_y_sin_cookie()
    {
        var account = await AccountAsync();

        using var response = await CallbackAsync(account.Org, principal: null);

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.OriginalString.Should().Be($"{SpaCallback}#error=external_auth_failed");
        RefreshCookie(response).Should().BeNull();
    }

    [Fact]
    public async Task El_callback_con_el_login_externo_fallido_redirige_con_el_codigo_y_sin_cookie()
    {
        // Sin vínculo previo ni email del proveedor, el login externo falla.
        var account = await AccountAsync();

        using var response = await CallbackAsync(account.Org, GooglePrincipal(email: null));

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.OriginalString.Should().Be($"{SpaCallback}#error=GEN_VALIDATION_FAILED");
        RefreshCookie(response).Should().BeNull();
    }

    // ── Logout (1an3cktg5zf) ──────────────────────────────────────────────

    private Task<ApiResult> Logout(Guid org, string? cookieToken, string? csrfHeader = "ReservArte") =>
        PostWithCookie($"{Auth}/logout", org, cookieToken, csrfHeader);

    [Fact]
    public async Task El_logout_revoca_y_un_refresh_posterior_da_401()
    {
        var account = await AccountAsync();
        var token = await StoredRefreshTokenAsync(account);

        var result = await Logout(account.Org, token);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Body.GetProperty("data").ValueKind.Should().Be(JsonValueKind.Null);
        IsDeletion(RefreshCookie(result)).Should().BeTrue("el logout borra la cookie");
        (await IsRevokedAsync(account, token)).Should().BeTrue();

        var refresh = await RefreshWithCookie(account.Org, token);
        refresh.Status.Should().Be(HttpStatusCode.Unauthorized);
        refresh.ErrorCode.Should().Be("AUTH_REFRESH_INVALID");
    }

    [Fact]
    public async Task El_logout_solo_revoca_el_token_de_la_cookie()
    {
        var account = await AccountAsync();
        var thisDevice = await StoredRefreshTokenAsync(account);
        var otherDevice = await StoredRefreshTokenAsync(account);

        (await Logout(account.Org, thisDevice)).Status.Should().Be(HttpStatusCode.OK);

        (await IsRevokedAsync(account, thisDevice)).Should().BeTrue();
        (await IsRevokedAsync(account, otherDevice)).Should().BeFalse("cerrar sesión en un dispositivo no cierra los demás");
    }

    [Theory]
    [InlineData("sin cookie")]
    [InlineData("revocado")]
    [InlineData("desconocido")]
    public async Task El_logout_es_idempotente_y_responde_200(string kind)
    {
        var account = await AccountAsync();
        var token = kind switch
        {
            "revocado" => await StoredRefreshTokenAsync(account, revoked: true),
            "desconocido" => Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)),
            _ => null,
        };

        var result = await Logout(account.Org, token);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Body.GetProperty("data").ValueKind.Should().Be(JsonValueKind.Null);
        IsDeletion(RefreshCookie(result)).Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("XMLHttpRequest")]
    public async Task El_logout_sin_cabecera_da_403_y_no_revoca(string? csrfHeader)
    {
        var account = await AccountAsync();
        var token = await StoredRefreshTokenAsync(account);

        var result = await Logout(account.Org, token, csrfHeader);

        result.Status.Should().Be(HttpStatusCode.Forbidden);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be("AUTH_CSRF_REQUIRED");
        RefreshCookie(result).Should().BeNull();
        (await IsRevokedAsync(account, token)).Should().BeFalse();
    }
}
