using System.Net;
using System.Text;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Persistence;
using ReservArte.IntegrationTests.Infrastructure;
using ReservArte.Shared.Api;
using Xunit;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Comprobar la conexión con Meta (`1an3cktg5xt`, H-51, H-62): <c>GET
/// /api/v1/organization/whatsapp/meta/status</c> llama a la Graph API con el número y el token
/// descifrado del centro. La Graph API es un manejador HTTP falso en todos los <c>HttpClient</c>
/// de la API. Solo Admin; el token nunca sale en la respuesta. Tests de aceptación escritos por
/// Claude (H-69): el implementador no los modifica.
/// </summary>
[Collection(ApiCollection.Name)]
public class MetaStatusTests(ApiFactory factory)
{
    private const string Url = "/api/v1/organization/whatsapp/meta/status";
    private const string PhoneNumberId = "106540352242922";
    private const string Token = "EAAG-token-de-meta-para-comprobar-321";

    /// <summary>Graph API falsa: responde con <see cref="Respond"/> y guarda lo que recibe.</summary>
    private sealed class FakeGraph : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } =
            _ => new HttpResponseMessage(HttpStatusCode.InternalServerError);

        public void Reset(Func<HttpRequestMessage, HttpResponseMessage>? respond)
        {
            Requests.Clear();
            Respond = respond ?? (_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        }

        public List<(HttpMethod Method, string Url, string? Authorization)> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((request.Method, request.RequestUri!.ToString(), request.Headers.Authorization?.ToString()));
            return Task.FromResult(Respond(request));
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static readonly string Connected =
        $$"""{"display_phone_number":"+34 600 11 22 33","verified_name":"More Than Brows","id":"{{PhoneNumberId}}"}""";

    // Una sola variante de la API por clase, compartida (la colección es secuencial): cada
    // WithWebHostBuilder abre vigilantes de ficheros (inotify) y en Linux el límite por usuario es 128.
    private static readonly FakeGraph SharedFakeGraph = new();
    private static WebApplicationFactory<Program>? _api;

    private (WebApplicationFactory<Program> Api, FakeGraph Graph) Api(Func<HttpRequestMessage, HttpResponseMessage>? respond = null)
    {
        SharedFakeGraph.Reset(respond);
        _api ??= factory.WithWebHostBuilder(b =>
        {
            b.ConfigureTestServices(services => services.ConfigureAll<HttpClientFactoryOptions>(o =>
            {
                o.HttpMessageHandlerBuilderActions.Add(h => h.PrimaryHandler = SharedFakeGraph);
                o.HandlerLifetime = Timeout.InfiniteTimeSpan;
            }));
        });
        return (_api, SharedFakeGraph);
    }

    private async Task<(Guid Org, string Token)> AdminAsync()
    {
        var org = await factory.CreateOrganizationAsync();
        var admin = await factory.CreateEmployeeAsync(org, Roles.Admin);
        return (org, await factory.TokenForAsync(org, admin.Id));
    }

    private async Task<(Guid Org, string Token)> MetaCentreAsync(string phoneNumberId = PhoneNumberId, string accessToken = Token)
    {
        var (org, token) = await AdminAsync();
        var put = await factory.SendAsync(HttpMethod.Put, "/api/v1/organization/whatsapp", org, token,
            new { provider = "meta", wahaSession = (string?)null, metaPhoneNumberId = phoneNumberId, metaAccessToken = accessToken, acceptWahaRisk = false });
        put.Status.Should().Be(HttpStatusCode.OK);
        return (org, token);
    }

    [Fact]
    public async Task Con_numero_y_token_validos_esta_connected_y_muestra_el_numero()
    {
        var (org, token) = await MetaCentreAsync();
        var (api, graph) = Api(_ => Json(HttpStatusCode.OK, Connected));

        var result = await api.SendAsync(HttpMethod.Get, Url, org, token);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Data.GetProperty("status").GetString().Should().Be("connected");
        result.Data.GetProperty("displayPhoneNumber").GetString().Should().Be("+34 600 11 22 33");
        result.Body.GetRawText().Should().NotContain(Token);

        var request = graph.Requests.Should().ContainSingle().Subject;
        request.Method.Should().Be(HttpMethod.Get);
        request.Url.Should().Be($"https://graph.facebook.com/v21.0/{PhoneNumberId}?fields=display_phone_number,verified_name");
        request.Authorization.Should().Be($"Bearer {Token}");
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task Si_Meta_rechaza_las_credenciales_esta_invalid_credentials(HttpStatusCode metaStatus)
    {
        var (org, token) = await MetaCentreAsync();
        var (api, graph) = Api(_ => Json(metaStatus, """{"error":{"message":"Invalid OAuth access token.","type":"OAuthException","code":190}}"""));

        var result = await api.SendAsync(HttpMethod.Get, Url, org, token);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.Data.GetProperty("status").GetString().Should().Be("invalid_credentials");
        result.Data.GetProperty("displayPhoneNumber").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
        result.Body.GetRawText().Should().NotContain(Token);
    }

    [Fact]
    public async Task Un_token_guardado_que_no_se_puede_descifrar_es_invalid_credentials_sin_llamar_a_Meta()
    {
        var (org, token) = await MetaCentreAsync();
        await using (var scope = factory.CreateTenantScope(org))
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.OrganizationWhatsAppSettings.SingleAsync();
            row.MetaAccessTokenProtected = "CfDJ8-texto-manipulado";
            await db.SaveChangesAsync();
        }

        var (api, graph) = Api(_ => Json(HttpStatusCode.OK, Connected));

        var result = await api.SendAsync(HttpMethod.Get, Url, org, token);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.Data.GetProperty("status").GetString().Should().Be("invalid_credentials");
        graph.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData("none")]
    [InlineData("waha")]
    public async Task Un_centro_que_no_usa_Meta_esta_not_configured_sin_llamar_a_Meta(string provider)
    {
        var (org, token) = provider == "none" ? await AdminAsync() : await MetaCentreAsync();
        if (provider == "waha")
        {
            // Conserva el número y el token de Meta guardados: lo que cuenta es el proveedor.
            // Centro sin servidor de WAHA: el cambio se escribe en la base, no con un PUT.
            await using (var scope = factory.CreateTenantScope(org))
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var row = await db.OrganizationWhatsAppSettings.SingleAsync();
                row.Provider = "waha";
                await db.SaveChangesAsync();
            }
        }

        var (api, graph) = Api(_ => Json(HttpStatusCode.OK, Connected));

        var result = await api.SendAsync(HttpMethod.Get, Url, org, token);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Data.GetProperty("status").GetString().Should().Be("not_configured");
        result.Data.GetProperty("displayPhoneNumber").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
        graph.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Con_Meta_caido_responde_502()
    {
        var (org, token) = await MetaCentreAsync();
        var (api, graph) = Api(_ => throw new HttpRequestException("Name or service not known"));

        var result = await api.SendAsync(HttpMethod.Get, Url, org, token);

        result.Status.Should().Be(HttpStatusCode.BadGateway);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be("ORG_WHATSAPP_UNAVAILABLE");
        result.Body.GetRawText().Should().NotContain(Token);
    }

    [Fact]
    public async Task Un_error_interno_de_Meta_responde_502()
    {
        var (org, token) = await MetaCentreAsync();
        var (api, graph) = Api(_ => Json(HttpStatusCode.InternalServerError, """{"error":{"message":"Service temporarily unavailable","code":2}}"""));

        var result = await api.SendAsync(HttpMethod.Get, Url, org, token);

        result.Status.Should().Be(HttpStatusCode.BadGateway);
        result.ErrorCode.Should().Be("ORG_WHATSAPP_UNAVAILABLE");
    }

    [Theory]
    [InlineData(Roles.Manager)]
    [InlineData(Roles.Employee)]
    public async Task Solo_un_admin_comprueba_la_conexion(string rol)
    {
        var (org, _) = await MetaCentreAsync();
        var other = await factory.CreateEmployeeAsync(org, rol);
        var token = await factory.TokenForAsync(org, other.Id);
        var (api, graph) = Api(_ => Json(HttpStatusCode.OK, Connected));

        var result = await api.SendAsync(HttpMethod.Get, Url, org, token);

        result.Status.Should().Be(HttpStatusCode.Forbidden);
        result.ErrorCode.Should().Be(ErrorCodes.GenForbidden);
        graph.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Cada_centro_comprueba_su_numero_y_su_token_aunque_otro_se_configure_despues()
    {
        var (org, token) = await MetaCentreAsync("111111111111111", "EAAG-token-del-primero");
        await MetaCentreAsync("222222222222222", "EAAG-token-del-segundo");
        var (withoutRow, tokenWithoutRow) = await AdminAsync();
        var (api, graph) = Api(_ => Json(HttpStatusCode.OK, Connected));

        (await api.SendAsync(HttpMethod.Get, Url, org, token)).Data.GetProperty("status").GetString().Should().Be("connected");
        (await api.SendAsync(HttpMethod.Get, Url, withoutRow, tokenWithoutRow)).Data.GetProperty("status").GetString()
            .Should().Be("not_configured", "un centro sin fila no usa la de otro");

        var request = graph.Requests.Should().ContainSingle().Subject;
        request.Url.Should().Contain("/111111111111111?");
        request.Authorization.Should().Be("Bearer EAAG-token-del-primero");
    }

    [Fact]
    public async Task Un_token_de_otro_centro_no_comprueba_su_conexion()
    {
        var (org, _) = await MetaCentreAsync();
        var (_, foreignToken) = await AdminAsync();
        var (api, graph) = Api(_ => Json(HttpStatusCode.OK, Connected));

        var result = await api.SendAsync(HttpMethod.Get, Url, org, foreignToken);

        result.Status.Should().Be(HttpStatusCode.Forbidden);
        result.ErrorCode.Should().Be(ErrorCodes.OrgTenantMismatch);
        graph.Requests.Should().BeEmpty();
    }
}
