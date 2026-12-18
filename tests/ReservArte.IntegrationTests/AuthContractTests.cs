using System.Net;
using System.Net.Http.Headers;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using ReservArte.IntegrationTests.Infrastructure;
using ReservArte.Shared.Api;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Contrato HTTP de <c>/api/v1/auth</c> (RA-869f6r81n): el mapa único de códigos
/// y la unificación de <c>AuthResult</c> con <c>Result</c> no deben cambiar ningún
/// status. El registro no pasa por el límite de login, así que el flujo completo
/// (registro, refresco y rotación) sale de una cuenta nueva.
/// </summary>
[Collection(ApiCollection.Name)]
public class AuthContractTests(ApiFactory factory)
{
    private const string Auth = "/api/v1/auth";

    [Fact]
    public async Task Registro_refresco_y_rotacion_del_refresh_token()
    {
        var registered = await Register(TestData.UniqueEmail("registro"));
        registered.Status.Should().Be(HttpStatusCode.OK);
        registered.ShouldBeEnvelope(success: true);
        registered.Data.GetProperty("accessToken").GetString().Should().NotBeNullOrEmpty();
        registered.Data.TryGetProperty("refreshToken", out _).Should().BeFalse("solo viaja en la cookie (1an3cktg5zk)");
        var refresh = RefreshCookieValue(registered.Headers)!;

        var (renewedStatus, renewedCookie) = await RefreshWithCookieAsync(refresh);
        var (reusedStatus, _) = await RefreshWithCookieAsync(refresh);

        renewedStatus.Should().Be(HttpStatusCode.OK);
        renewedCookie.Should().NotBeNullOrEmpty().And.NotBe(refresh);
        reusedStatus.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>Valor de la cookie <c>ra_refresh</c> de la respuesta, ya descodificado.</summary>
    private static string? RefreshCookieValue(HttpResponseHeaders headers) =>
        headers.TryGetValues("Set-Cookie", out var values)
            ? values.Where(v => v.StartsWith("ra_refresh=", StringComparison.Ordinal))
                .Select(v => Uri.UnescapeDataString(v.Split(';')[0]["ra_refresh=".Length..]))
                .SingleOrDefault()
            : null;

    /// <summary>POST refresh-token como el navegador: con la cookie y la cabecera anti-CSRF.</summary>
    private async Task<(HttpStatusCode Status, string? Cookie)> RefreshWithCookieAsync(string refresh)
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{Auth}/refresh-token");
        request.Headers.Add("X-Organization-Id", TestData.OrgA.ToString());
        request.Headers.Add("X-Requested-With", "ReservArte");
        request.Headers.Add("Cookie", $"ra_refresh={Uri.EscapeDataString(refresh)}");
        using var response = await client.SendAsync(request);
        return (response.StatusCode, RefreshCookieValue(response.Headers));
    }

    [Fact]
    public async Task Un_registro_con_un_email_ya_usado_da_409()
    {
        var email = TestData.UniqueEmail("repetida");
        (await Register(email)).Status.Should().Be(HttpStatusCode.OK);

        var result = await Register(email.ToUpperInvariant());

        result.Status.Should().Be(HttpStatusCode.Conflict);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.GenConflict);
    }

    [Fact]
    public async Task Un_registro_invalido_da_400_con_los_campos_en_camelCase()
    {
        var result = await factory.SendAsync(HttpMethod.Post, $"{Auth}/register", TestData.OrgA, token: null,
            new { email = "mal", password = "corta", firstName = "", lastName = "Prueba" });

        result.Status.Should().Be(HttpStatusCode.BadRequest);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.GenValidationFailed);
        result.Body.GetProperty("error").GetProperty("details").EnumerateArray()
            .Select(d => d.GetProperty("field").GetString())
            .Should().Contain(["email", "password", "firstName", "acceptedTerms", "acceptedPrivacy"]);
    }

    [Fact]
    public async Task Un_login_con_la_contrasena_incorrecta_da_401_AUTH_INVALID_CREDENTIALS()
    {
        var result = await factory.SendAsync(HttpMethod.Post, $"{Auth}/login", TestData.OrgA, token: null,
            new { email = TestData.AdminA.Email, password = "No-Es-La-Buena-1" });

        result.Status.Should().Be(HttpStatusCode.Unauthorized);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.AuthInvalidCredentials);
    }

    [Fact]
    public async Task Un_refresh_token_inventado_da_401_AUTH_REFRESH_INVALID()
    {
        // En el cuerpo ya no se lee (1an3cktg5zk): sin cookie, 401 igual.
        var result = await factory.SendAsync(HttpMethod.Post, $"{Auth}/refresh-token", TestData.OrgA, token: null,
            new { refreshToken = "no-existe" });

        result.Status.Should().Be(HttpStatusCode.Unauthorized);
        result.ErrorCode.Should().Be(ErrorCodes.AuthRefreshInvalid);
    }

    [Fact]
    public async Task Un_login_con_espacios_y_mayusculas_en_el_email_da_200()
    {
        // Usar una instancia de API diferente para no afectar al rate limiter compartido
        await using var api = factory.WithWebHostBuilder(_ => { });

        var email = TestData.UniqueEmail("login");
        var registered = await api.SendAsync(HttpMethod.Post, $"{Auth}/register", TestData.OrgA, token: null, new
        {
            email,
            password = "Registro123!",
            firstName = "Nueva",
            lastName = "Registrada",
            acceptedTerms = true,
            acceptedPrivacy = true,
            acceptedTermsVersion = "1.0",
            acceptedPrivacyVersion = "1.0",
            acceptedDataProcessing = true,
        });
        registered.Status.Should().Be(HttpStatusCode.OK);

        // El login con el mismo email pero en mayúsculas y con espacios alrededor debe funcionar
        var result = await api.SendAsync(HttpMethod.Post, $"{Auth}/login", TestData.OrgA, token: null,
            new { email = $"  {email.ToUpperInvariant()}  ", password = "Registro123!" });

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
    }

    private Task<ApiResult> Register(string email) =>
        factory.SendAsync(HttpMethod.Post, $"{Auth}/register", TestData.OrgA, token: null, new
        {
            email,
            password = "Registro123!",
            firstName = "Nueva",
            lastName = "Registrada",
            acceptedTerms = true,
            acceptedPrivacy = true,
            acceptedTermsVersion = "1.0",
            acceptedPrivacyVersion = "1.0",
            acceptedDataProcessing = true,
        });
}
