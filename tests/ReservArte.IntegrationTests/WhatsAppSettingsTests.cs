using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Persistence;
using ReservArte.IntegrationTests.Infrastructure;
using ReservArte.Shared.Api;
using Xunit;

namespace ReservArte.IntegrationTests;

/// <summary>
/// WhatsApp del centro (`1an3cktg5xq`, H-51, H-62, H-66): <c>GET|PUT /api/v1/organization/whatsapp</c>,
/// solo Admin. El token de Meta se guarda cifrado con <see cref="ISecretProtector"/> y nunca se
/// devuelve; vacío conserva el guardado. Pasar a WAHA exige aceptar el riesgo y registra quién y
/// cuándo. Desde `1an3ckth3vv` (A2) el centro no elige sesión de WAHA (es siempre <c>default</c>):
/// pasar a WAHA exige que el operador le haya asignado un servidor (<see cref="WahaServers"/>), y la
/// lectura dice si lo tiene (<c>wahaServerAssigned</c>). Cada test usa un centro propio. Tests de
/// aceptación escritos por Claude (H-69): el implementador no los modifica.
/// </summary>
[Collection(ApiCollection.Name)]
public class WhatsAppSettingsTests(ApiFactory factory)
{
    private const string Url = "/api/v1/organization/whatsapp";
    private const string Token = "EAAG-token-de-meta-en-claro-987";

    // Una sola variante de la API por clase (inotify), con los servidores de WAHA del grupo de centros.
    private static WebApplicationFactory<Program>? _api;

    private WebApplicationFactory<Program> Api => _api ??= factory.WithWebHostBuilder(WahaServers.Configure);

    /// <summary>Centro nuevo con su Admin; con <paramref name="wahaServer"/>, con servidor de WAHA asignado.</summary>
    private async Task<(Guid Org, int AdminId, string AdminToken)> CentreAsync(bool wahaServer = false)
    {
        var org = wahaServer ? (await factory.CreateCentreWithServerAsync()).Org : await factory.CreateOrganizationAsync();
        var admin = await factory.CreateEmployeeAsync(org, Roles.Admin);
        return (org, admin.Id, await factory.TokenForAsync(org, admin.Id));
    }

    private Task<ApiResult> Get(Guid org, string? token) => Api.SendAsync(HttpMethod.Get, Url, org, token);

    private Task<ApiResult> Put(Guid org, string? token, object body) =>
        Api.SendAsync(HttpMethod.Put, Url, org, token, body);

    private static object Meta(string phoneNumberId = "106540352242922", string? token = Token) =>
        new { provider = "meta", metaPhoneNumberId = phoneNumberId, metaAccessToken = token, acceptWahaRisk = false };

    private static object Waha(bool accept = true) =>
        new { provider = "waha", metaPhoneNumberId = (string?)null, metaAccessToken = (string?)null, acceptWahaRisk = accept };

    private static object None() =>
        new { provider = "none", metaPhoneNumberId = (string?)null, metaAccessToken = (string?)null, acceptWahaRisk = false };

    private async Task<List<OrganizationWhatsAppSettings>> RowsAsync(Guid organizationId)
    {
        await using var scope = factory.CreateTenantScope(organizationId);
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>()
            .OrganizationWhatsAppSettings.AsNoTracking().ToListAsync();
    }

    private string Unprotect(string protectedText)
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<ISecretProtector>().Unprotect(protectedText);
    }

    private static IEnumerable<string?> Fields(ApiResult result) =>
        result.Body.GetProperty("error").GetProperty("details").EnumerateArray()
            .Select(d => d.GetProperty("field").GetString());

    // ── Lectura ───────────────────────────────────────────────────────────

    [Fact]
    public async Task Un_centro_sin_whatsapp_lee_el_proveedor_none_sin_crear_la_fila()
    {
        var (org, _, token) = await CentreAsync();

        var result = await Get(org, token);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Data.GetProperty("provider").GetString().Should().Be("none");
        result.Data.TryGetProperty("wahaSession", out _).Should().BeFalse("la sesión ya no la elige el centro");
        result.Data.GetProperty("wahaServerAssigned").GetBoolean().Should().BeFalse();
        result.Data.GetProperty("metaPhoneNumberId").ValueKind.Should().Be(JsonValueKind.Null);
        result.Data.GetProperty("metaTokenConfigured").GetBoolean().Should().BeFalse();
        result.Data.GetProperty("wahaRiskAcceptedAt").ValueKind.Should().Be(JsonValueKind.Null);
        (await RowsAsync(org)).Should().BeEmpty("leer no crea la fila");
    }

    // ── Meta ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task Un_admin_pasa_a_Meta_y_el_token_se_guarda_cifrado_y_nunca_se_devuelve()
    {
        var (org, _, token) = await CentreAsync();

        var put = await Put(org, token, Meta());

        put.Status.Should().Be(HttpStatusCode.OK);
        put.ShouldBeEnvelope(success: true);
        put.Data.GetProperty("provider").GetString().Should().Be("meta");
        put.Data.GetProperty("metaPhoneNumberId").GetString().Should().Be("106540352242922");
        put.Data.GetProperty("metaTokenConfigured").GetBoolean().Should().BeTrue();
        put.Body.GetRawText().Should().NotContain(Token);

        var get = await Get(org, token);
        get.Data.GetProperty("provider").GetString().Should().Be("meta");
        get.Data.GetProperty("metaTokenConfigured").GetBoolean().Should().BeTrue();
        get.Body.GetRawText().Should().NotContain(Token);

        var row = (await RowsAsync(org)).Should().ContainSingle().Subject;
        row.Provider.Should().Be(WhatsAppProviders.Meta);
        row.MetaAccessTokenProtected.Should().NotBeNullOrEmpty().And.NotContain(Token, "en la base el token no está en claro");
        Unprotect(row.MetaAccessTokenProtected!).Should().Be(Token);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Sin_token_guardado_pasar_a_Meta_exige_el_token(string? emptyToken)
    {
        var (org, _, token) = await CentreAsync();

        var result = await Put(org, token, Meta(token: emptyToken));

        result.Status.Should().Be(HttpStatusCode.BadRequest);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.GenValidationFailed);
        Fields(result).Should().Contain("metaAccessToken");
        (await RowsAsync(org)).Should().BeEmpty();
    }

    [Fact]
    public async Task Con_token_guardado_un_token_vacio_conserva_el_guardado()
    {
        var (org, _, token) = await CentreAsync();
        (await Put(org, token, Meta())).Status.Should().Be(HttpStatusCode.OK);
        var before = (await RowsAsync(org)).Single().MetaAccessTokenProtected;

        var result = await Put(org, token, Meta(phoneNumberId: "200300400500", token: ""));

        result.Status.Should().Be(HttpStatusCode.OK);
        result.Data.GetProperty("metaPhoneNumberId").GetString().Should().Be("200300400500");
        result.Data.GetProperty("metaTokenConfigured").GetBoolean().Should().BeTrue();
        var row = (await RowsAsync(org)).Single();
        row.MetaPhoneNumberId.Should().Be("200300400500");
        row.MetaAccessTokenProtected.Should().Be(before);
        Unprotect(row.MetaAccessTokenProtected!).Should().Be(Token);
    }

    [Fact]
    public async Task Un_token_nuevo_sustituye_al_guardado()
    {
        var (org, _, token) = await CentreAsync();
        (await Put(org, token, Meta())).Status.Should().Be(HttpStatusCode.OK);

        (await Put(org, token, Meta(token: "EAAG-otro-token"))).Status.Should().Be(HttpStatusCode.OK);

        Unprotect((await RowsAsync(org)).Single().MetaAccessTokenProtected!).Should().Be("EAAG-otro-token");
    }

    // ── WAHA ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task Pasar_a_WAHA_sin_aceptar_el_riesgo_da_400_y_no_guarda_nada()
    {
        var (org, _, token) = await CentreAsync(wahaServer: true);

        var result = await Put(org, token, Waha(accept: false));

        result.Status.Should().Be(HttpStatusCode.BadRequest);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.GenValidationFailed);
        Fields(result).Should().Contain("acceptWahaRisk");
        (await RowsAsync(org)).Should().BeEmpty();
    }

    [Fact]
    public async Task Pasar_a_WAHA_aceptando_el_riesgo_registra_quien_y_cuando()
    {
        var (org, adminId, token) = await CentreAsync(wahaServer: true);
        var before = DateTime.UtcNow.AddSeconds(-5);

        var result = await Put(org, token, Waha());

        result.Status.Should().Be(HttpStatusCode.OK);
        result.Data.GetProperty("provider").GetString().Should().Be("waha");
        result.Data.GetProperty("wahaServerAssigned").GetBoolean().Should().BeTrue();
        result.Data.TryGetProperty("wahaSession", out _).Should().BeFalse();
        result.Data.GetProperty("wahaRiskAcceptedAt").GetString().Should().EndWith("Z");

        var row = (await RowsAsync(org)).Single();
        row.Provider.Should().Be(WhatsAppProviders.Waha);
        row.WahaSession.Should().BeNull("la sesión ya no se guarda: es siempre default");
        row.WahaRiskAcceptedByUserId.Should().Be(adminId);
        row.WahaRiskAcceptedAt.Should().NotBeNull().And.BeOnOrAfter(before).And.BeOnOrBefore(DateTime.UtcNow.AddSeconds(5));

        var get = await Get(org, token);
        get.Data.GetProperty("wahaRiskAcceptedAt").GetString().Should().EndWith("Z");
        get.Data.GetProperty("wahaServerAssigned").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Pasar_a_WAHA_sin_servidor_asignado_da_409_y_no_guarda_nada()
    {
        var (org, _, token) = await CentreAsync();

        var result = await Put(org, token, Waha());

        result.Status.Should().Be(HttpStatusCode.Conflict);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be("ORG_WHATSAPP_NO_WAHA_SERVER");
        (await RowsAsync(org)).Should().BeEmpty();
    }

    [Fact]
    public async Task Una_sesion_enviada_en_el_cuerpo_se_ignora()
    {
        var (org, _, token) = await CentreAsync(wahaServer: true);

        var result = await Put(org, token, new
        {
            provider = "waha",
            wahaSession = "../sessions?all=true#",
            metaPhoneNumberId = (string?)null,
            metaAccessToken = (string?)null,
            acceptWahaRisk = true,
        });

        result.Status.Should().Be(HttpStatusCode.OK);
        (await RowsAsync(org)).Single().WahaSession.Should().BeNull();
    }

    [Fact]
    public async Task Un_centro_con_servidor_lo_ve_en_la_lectura_aunque_use_otro_proveedor()
    {
        var (org, _, token) = await CentreAsync(wahaServer: true);

        var result = await Get(org, token);

        result.Data.GetProperty("provider").GetString().Should().Be("none");
        result.Data.GetProperty("wahaServerAssigned").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Volver_a_none_se_guarda()
    {
        var (org, _, token) = await CentreAsync(wahaServer: true);
        (await Put(org, token, Waha())).Status.Should().Be(HttpStatusCode.OK);

        var result = await Put(org, token, None());

        result.Status.Should().Be(HttpStatusCode.OK);
        result.Data.GetProperty("provider").GetString().Should().Be("none");
        (await RowsAsync(org)).Single().Provider.Should().Be(WhatsAppProviders.None);
    }

    // ── Autorización y aislamiento ─────────────────────────────────────────

    [Theory]
    [InlineData(Roles.Manager)]
    [InlineData(Roles.Employee)]
    public async Task Solo_un_admin_lee_o_cambia_el_whatsapp(string rol)
    {
        var (org, _, _) = await CentreAsync();
        var other = await factory.CreateEmployeeAsync(org, rol);
        var token = await factory.TokenForAsync(org, other.Id);

        var read = await Get(org, token);
        var write = await Put(org, token, Meta());

        foreach (var result in new[] { read, write })
        {
            result.Status.Should().Be(HttpStatusCode.Forbidden);
            result.ShouldBeEnvelope(success: false);
            result.ErrorCode.Should().Be(ErrorCodes.GenForbidden);
        }

        (await RowsAsync(org)).Should().BeEmpty();
    }

    [Fact]
    public async Task Sin_sesion_responde_401()
    {
        var (org, _, _) = await CentreAsync();

        (await Get(org, null)).Status.Should().Be(HttpStatusCode.Unauthorized);
        (await Put(org, null, Meta())).Status.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task El_whatsapp_de_un_centro_no_toca_ni_muestra_el_de_otro()
    {
        var (one, _, tokenOne) = await CentreAsync();
        var (other, _, tokenOther) = await CentreAsync(wahaServer: true);
        (await Put(other, tokenOther, Waha())).Status.Should().Be(HttpStatusCode.OK);

        (await Put(one, tokenOne, Meta())).Status.Should().Be(HttpStatusCode.OK);

        (await RowsAsync(other)).Single().Provider.Should().Be("waha");
        var readOther = await Get(other, tokenOther);
        readOther.Data.GetProperty("provider").GetString().Should().Be("waha");
        readOther.Data.GetProperty("metaTokenConfigured").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Un_token_de_otro_centro_no_escribe_su_whatsapp()
    {
        var (org, _, _) = await CentreAsync();
        var (_, _, foreignToken) = await CentreAsync();

        var result = await Put(org, foreignToken, Meta());

        result.Status.Should().Be(HttpStatusCode.Forbidden);
        result.ErrorCode.Should().Be(ErrorCodes.OrgTenantMismatch);
        (await RowsAsync(org)).Should().BeEmpty();
    }
}
