using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using ReservArte.Domain.Entities;
using ReservArte.IntegrationTests.Infrastructure;
using ReservArte.Shared.Api;
using Xunit;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Vincular el número del centro con WAHA (`1an3cktg5xr`, H-51): arrancar la sesión, leer su estado
/// normalizado y el QR. WAHA es un manejador HTTP falso en todos los <c>HttpClient</c> de la API; la
/// URL y la clave vienen de <c>WhatsApp:Waha</c>. Solo Admin; un centro que no usa WAHA recibe 409 y
/// WAHA caído o con error, 502. Tests de aceptación escritos por Claude (H-69): el implementador no
/// los modifica.
/// </summary>
[Collection(ApiCollection.Name)]
public class WahaSessionTests(ApiFactory factory)
{
    private const string Base = "/api/v1/organization/whatsapp/waha";
    private const string WahaUrl = "http://waha.test:3000";
    private const string ApiKey = "clave-waha-de-pruebas";

    /// <summary>WAHA falso: responde con <see cref="Respond"/> y guarda lo que recibe.</summary>
    private sealed class FakeWaha : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } =
            _ => new HttpResponseMessage(HttpStatusCode.InternalServerError);

        public void Reset(Func<HttpRequestMessage, HttpResponseMessage>? respond)
        {
            Requests.Clear();
            Respond = respond ?? (_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        }

        public List<(HttpMethod Method, string Url, string? ApiKey, string? Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            var key = request.Headers.TryGetValues("X-Api-Key", out var values) ? values.Single() : null;
            Requests.Add((request.Method, request.RequestUri!.ToString(), key, body));
            return Respond(request);
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    // Una sola variante de la API por clase, compartida (la colección es secuencial): cada
    // WithWebHostBuilder abre vigilantes de ficheros (inotify) y en Linux el límite por usuario es 128.
    private static readonly FakeWaha SharedFakeWaha = new();
    private static WebApplicationFactory<Program>? _api;

    private (WebApplicationFactory<Program> Api, FakeWaha Waha) Api(Func<HttpRequestMessage, HttpResponseMessage>? respond = null)
    {
        SharedFakeWaha.Reset(respond);
        _api ??= factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("WhatsApp:Waha:BaseUrl", WahaUrl);
            b.UseSetting("WhatsApp:Waha:ApiKey", ApiKey);
            b.ConfigureTestServices(services => services.ConfigureAll<HttpClientFactoryOptions>(o =>
            {
                o.HttpMessageHandlerBuilderActions.Add(h => h.PrimaryHandler = SharedFakeWaha);
                o.HandlerLifetime = Timeout.InfiniteTimeSpan;
            }));
        });
        return (_api, SharedFakeWaha);
    }

    private async Task<(Guid Org, string Token)> AdminAsync()
    {
        var org = await factory.CreateOrganizationAsync();
        var admin = await factory.CreateEmployeeAsync(org, Roles.Admin);
        return (org, await factory.TokenForAsync(org, admin.Id));
    }

    private async Task<(Guid Org, string Token)> WahaCentreAsync(string session = "centro-1")
    {
        var (org, token) = await AdminAsync();
        var put = await factory.SendAsync(HttpMethod.Put, "/api/v1/organization/whatsapp", org, token,
            new { provider = "waha", wahaSession = session, metaPhoneNumberId = (string?)null, metaAccessToken = (string?)null, acceptWahaRisk = true });
        put.Status.Should().Be(HttpStatusCode.OK);
        return (org, token);
    }

    // ── Arrancar la sesión ────────────────────────────────────────────────

    [Fact]
    public async Task Start_arranca_en_WAHA_la_sesion_del_centro_con_la_clave()
    {
        var (org, token) = await WahaCentreAsync();
        var (api, waha) = Api(_ => Json(HttpStatusCode.Created, """{"name":"centro-1","status":"STARTING"}"""));

        var result = await api.SendAsync(HttpMethod.Post, $"{Base}/start", org, token);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Data.GetProperty("status").GetString().Should().Be("starting");
        var request = waha.Requests.Should().ContainSingle().Subject;
        request.Method.Should().Be(HttpMethod.Post);
        request.Url.Should().Be($"{WahaUrl}/api/sessions/start");
        request.ApiKey.Should().Be(ApiKey);
        JsonDocument.Parse(request.Body!).RootElement.GetProperty("name").GetString().Should().Be("centro-1");
    }

    // ── Estado ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("WORKING", "connected")]
    [InlineData("SCAN_QR_CODE", "waiting_qr")]
    [InlineData("STARTING", "starting")]
    [InlineData("FAILED", "disconnected")]
    [InlineData("STOPPED", "disconnected")]
    public async Task El_estado_de_WAHA_se_normaliza(string wahaStatus, string expected)
    {
        var (org, token) = await WahaCentreAsync();
        var (api, waha) = Api(_ => Json(HttpStatusCode.OK, $$"""{"name":"centro-1","status":"{{wahaStatus}}"}"""));

        var result = await api.SendAsync(HttpMethod.Get, $"{Base}/status", org, token);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Data.GetProperty("status").GetString().Should().Be(expected);
        var request = waha.Requests.Should().ContainSingle().Subject;
        request.Method.Should().Be(HttpMethod.Get);
        request.Url.Should().Be($"{WahaUrl}/api/sessions/centro-1");
        request.ApiKey.Should().Be(ApiKey);
    }

    [Fact]
    public async Task Una_sesion_que_WAHA_no_conoce_esta_not_configured()
    {
        var (org, token) = await WahaCentreAsync();
        var (api, waha) = Api(_ => Json(HttpStatusCode.NotFound, """{"message":"Session not found"}"""));

        var result = await api.SendAsync(HttpMethod.Get, $"{Base}/status", org, token);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.Data.GetProperty("status").GetString().Should().Be("not_configured");
    }

    [Fact]
    public async Task Cada_centro_consulta_su_propia_sesion()
    {
        var (org, token) = await WahaCentreAsync("centro-b");
        var (api, waha) = Api(_ => Json(HttpStatusCode.OK, """{"name":"centro-b","status":"WORKING"}"""));

        (await api.SendAsync(HttpMethod.Get, $"{Base}/status", org, token)).Status.Should().Be(HttpStatusCode.OK);

        waha.Requests.Should().ContainSingle().Which.Url.Should().Be($"{WahaUrl}/api/sessions/centro-b");
    }

    // ── QR ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task El_QR_se_devuelve_como_PNG_en_base64()
    {
        var (org, token) = await WahaCentreAsync();
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 250 };
        var (api, waha) = Api(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(png) { Headers = { ContentType = new("image/png") } },
        });

        var result = await api.SendAsync(HttpMethod.Get, $"{Base}/qr", org, token);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Data.GetProperty("qrPngBase64").GetString().Should().Be(Convert.ToBase64String(png));
        var request = waha.Requests.Should().ContainSingle().Subject;
        request.Url.Should().Be($"{WahaUrl}/api/centro-1/auth/qr?format=image");
        request.ApiKey.Should().Be(ApiKey);
    }

    // ── Errores ───────────────────────────────────────────────────────────

    public static TheoryData<string, string> Endpoints => new()
    {
        { "POST", "start" },
        { "GET", "status" },
        { "GET", "qr" },
    };

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Un_centro_que_no_usa_WAHA_recibe_409_sin_llamar_a_WAHA(string method, string action)
    {
        var (org, token) = await AdminAsync();
        var (api, waha) = Api();

        var result = await api.SendAsync(new HttpMethod(method), $"{Base}/{action}", org, token);

        result.Status.Should().Be(HttpStatusCode.Conflict);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be("ORG_WHATSAPP_NOT_WAHA");
        waha.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData("meta")]
    [InlineData("none")]
    public async Task Un_centro_que_deja_WAHA_recibe_409_aunque_conserve_la_sesion(string provider)
    {
        var (org, token) = await WahaCentreAsync();
        var put = await factory.SendAsync(HttpMethod.Put, "/api/v1/organization/whatsapp", org, token, new
        {
            provider,
            wahaSession = (string?)null,
            metaPhoneNumberId = provider == "meta" ? "106540352242922" : null,
            metaAccessToken = provider == "meta" ? "EAAG-token" : null,
            acceptWahaRisk = false,
        });
        put.Status.Should().Be(HttpStatusCode.OK);
        var (api, waha) = Api(_ => Json(HttpStatusCode.OK, """{"name":"centro-1","status":"WORKING"}"""));

        foreach (var (method, action) in new[] { ("POST", "start"), ("GET", "status"), ("GET", "qr") })
        {
            var result = await api.SendAsync(new HttpMethod(method), $"{Base}/{action}", org, token);
            result.Status.Should().Be(HttpStatusCode.Conflict);
            result.ErrorCode.Should().Be("ORG_WHATSAPP_NOT_WAHA");
        }

        waha.Requests.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Con_WAHA_caido_responde_502(string method, string action)
    {
        var (org, token) = await WahaCentreAsync();
        var (api, waha) = Api(_ => throw new HttpRequestException("Connection refused"));

        var result = await api.SendAsync(new HttpMethod(method), $"{Base}/{action}", org, token);

        result.Status.Should().Be(HttpStatusCode.BadGateway);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be("ORG_WHATSAPP_UNAVAILABLE");
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Un_error_de_WAHA_responde_502(string method, string action)
    {
        var (org, token) = await WahaCentreAsync();
        var (api, waha) = Api(_ => Json(HttpStatusCode.InternalServerError, """{"message":"boom"}"""));

        var result = await api.SendAsync(new HttpMethod(method), $"{Base}/{action}", org, token);

        result.Status.Should().Be(HttpStatusCode.BadGateway);
        result.ErrorCode.Should().Be("ORG_WHATSAPP_UNAVAILABLE");
    }

    [Theory]
    [InlineData(Roles.Manager)]
    [InlineData(Roles.Employee)]
    public async Task Solo_un_admin_usa_la_sesion_de_WAHA(string rol)
    {
        var (org, _) = await WahaCentreAsync();
        var other = await factory.CreateEmployeeAsync(org, rol);
        var token = await factory.TokenForAsync(org, other.Id);
        var (api, waha) = Api(_ => Json(HttpStatusCode.OK, """{"name":"centro-1","status":"WORKING"}"""));

        foreach (var (method, action) in new[] { ("POST", "start"), ("GET", "status"), ("GET", "qr") })
        {
            var result = await api.SendAsync(new HttpMethod(method), $"{Base}/{action}", org, token);
            result.Status.Should().Be(HttpStatusCode.Forbidden);
            result.ErrorCode.Should().Be(ErrorCodes.GenForbidden);
        }

        waha.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Sin_sesion_responde_401()
    {
        var (org, _) = await WahaCentreAsync();
        var (api, waha) = Api();

        (await api.SendAsync(HttpMethod.Get, $"{Base}/status", org, null)).Status.Should().Be(HttpStatusCode.Unauthorized);
        waha.Requests.Should().BeEmpty();
    }
}
