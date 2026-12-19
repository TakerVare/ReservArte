using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Persistence;
using ReservArte.IntegrationTests.Infrastructure;
using ReservArte.Shared.Api;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Consentimientos propios (1an3ckthc95, H-71): <c>GET /api/v1/account/consents</c> y
/// <c>PUT /api/v1/account/consents/{consentType}</c>. La ficha es la de clienta con el mismo Id
/// que la cuenta del token; la lógica es la de <c>SetConsentAsync</c> (H-47: retirar
/// <c>data_processing</c> da de baja la ficha).
/// </summary>
[Collection(ApiCollection.Name)]
public class AccountConsentsTests(ApiFactory factory)
{
    private const string Consents = "/api/v1/account/consents";

    private Task<ApiResult> Get(Guid org, string? token) =>
        factory.SendAsync(HttpMethod.Get, Consents, org, token);

    private Task<ApiResult> Set(Guid org, string? token, string type, bool granted) =>
        factory.SendAsync(HttpMethod.Put, $"{Consents}/{type}", org, token, new { granted });

    private static JsonElement Item(ApiResult result, string type) =>
        result.Data.EnumerateArray().Single(c => c.GetProperty("consentType").GetString() == type);

    private async Task<(Guid Org, Customer Customer, string Token)> CustomerAsync(Guid? org = null)
    {
        var center = org ?? await factory.CreateOrganizationAsync();
        var customer = await factory.CreateCustomerAsync(center);
        return (center, customer, await factory.TokenForAsync(center, customer.Id));
    }

    private async Task<Customer> StoredCustomerAsync(Guid org, int id)
    {
        await using var scope = factory.CreateTenantScope(org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Customers.AsNoTracking().SingleAsync(c => c.Id == id);
    }

    [Fact]
    public async Task Sin_token_da_401()
    {
        var result = await Get(TestData.OrgA, null);

        result.Status.Should().Be(HttpStatusCode.Unauthorized);
        result.ShouldBeEnvelope(success: false);
    }

    [Fact]
    public async Task Lista_todas_las_finalidades_tambien_las_nunca_dadas()
    {
        var (org, _, token) = await CustomerAsync();

        var result = await Get(org, token);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Data.EnumerateArray().Select(c => c.GetProperty("consentType").GetString())
            .Should().BeEquivalentTo(CustomerConsentTypes.All);
        var marketing = Item(result, CustomerConsentTypes.Marketing);
        marketing.GetProperty("isGranted").GetBoolean().Should().BeFalse();
        marketing.GetProperty("grantedAt").ValueKind.Should().Be(JsonValueKind.Null);
        marketing.GetProperty("revokedAt").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Dar_y_retirar_un_consentimiento_conserva_la_fecha_en_que_se_dio()
    {
        var (org, _, token) = await CustomerAsync();

        var given = await Set(org, token, CustomerConsentTypes.Marketing, true);

        given.Status.Should().Be(HttpStatusCode.OK);
        given.ShouldBeEnvelope(success: true);
        var afterGrant = Item(given, CustomerConsentTypes.Marketing);
        afterGrant.GetProperty("isGranted").GetBoolean().Should().BeTrue();
        var grantedAt = afterGrant.GetProperty("grantedAt").GetString();
        grantedAt.Should().NotBeNullOrEmpty().And.EndWith("Z");

        var revoked = await Set(org, token, CustomerConsentTypes.Marketing, false);

        revoked.Status.Should().Be(HttpStatusCode.OK);
        var afterRevoke = Item(revoked, CustomerConsentTypes.Marketing);
        afterRevoke.GetProperty("isGranted").GetBoolean().Should().BeFalse();
        afterRevoke.GetProperty("grantedAt").GetString().Should().Be(grantedAt);
        afterRevoke.GetProperty("revokedAt").GetString().Should().NotBeNullOrEmpty();

        var read = await Get(org, token);
        Item(read, CustomerConsentTypes.Marketing).GetProperty("isGranted").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Retirar_el_tratamiento_de_datos_da_de_baja_la_ficha_y_se_sigue_pudiendo_leer()
    {
        var (org, customer, token) = await CustomerAsync();
        (await Set(org, token, CustomerConsentTypes.DataProcessing, true)).Status.Should().Be(HttpStatusCode.OK);

        var result = await Set(org, token, CustomerConsentTypes.DataProcessing, false);

        result.Status.Should().Be(HttpStatusCode.OK);
        (await StoredCustomerAsync(org, customer.Id)).IsActive.Should().BeFalse();
        var read = await Get(org, token);
        read.Status.Should().Be(HttpStatusCode.OK);
        Item(read, CustomerConsentTypes.DataProcessing).GetProperty("isGranted").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Retirar_otra_finalidad_no_da_de_baja_la_ficha()
    {
        var (org, customer, token) = await CustomerAsync();
        await Set(org, token, CustomerConsentTypes.Photos, true);

        await Set(org, token, CustomerConsentTypes.Photos, false);

        (await StoredCustomerAsync(org, customer.Id)).IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task Sin_ficha_de_clienta_da_404_al_leer_y_al_cambiar()
    {
        var org = await factory.CreateOrganizationAsync();
        var employee = await factory.CreateEmployeeAsync(org);
        var token = await factory.TokenForAsync(org, employee.Id);

        var read = await Get(org, token);
        var write = await Set(org, token, CustomerConsentTypes.Marketing, true);

        read.Status.Should().Be(HttpStatusCode.NotFound);
        read.ShouldBeEnvelope(success: false);
        read.ErrorCode.Should().Be(ErrorCodes.GenNotFound);
        write.Status.Should().Be(HttpStatusCode.NotFound);
        write.ErrorCode.Should().Be(ErrorCodes.GenNotFound);
    }

    [Fact]
    public async Task Una_empleada_con_ficha_de_clienta_gestiona_los_suyos()
    {
        var org = await factory.CreateOrganizationAsync();
        var employee = await factory.CreateEmployeeAsync(org);
        await using (var scope = factory.CreateTenantScope(org))
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Customers.Add(new Customer
            {
                Id = employee.Id,
                OrganizationId = org,
                FirstName = employee.FirstName,
                LastName = employee.LastName,
                Email = employee.Email,
            });
            await db.SaveChangesAsync();
        }

        var token = await factory.TokenForAsync(org, employee.Id);

        var result = await Set(org, token, CustomerConsentTypes.WhatsApp, true);

        result.Status.Should().Be(HttpStatusCode.OK);
        Item(result, CustomerConsentTypes.WhatsApp).GetProperty("isGranted").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Una_finalidad_desconocida_da_400_en_consentType()
    {
        var (org, _, token) = await CustomerAsync();

        var result = await Set(org, token, "newsletter", true);

        result.Status.Should().Be(HttpStatusCode.BadRequest);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.GenValidationFailed);
        var detail = result.Body.GetProperty("error").GetProperty("details").EnumerateArray().Single();
        detail.GetProperty("field").GetString().Should().Be("consentType");
        detail.GetProperty("code").GetString().Should().Be("UnknownConsent");
    }

    [Fact]
    public async Task Cada_clienta_ve_y_cambia_solo_los_suyos()
    {
        var (org, mine, myToken) = await CustomerAsync();
        var (_, other, otherToken) = await CustomerAsync(org);
        await Set(org, otherToken, CustomerConsentTypes.Marketing, true);

        var mineRead = await Get(org, myToken);
        Item(mineRead, CustomerConsentTypes.Marketing).GetProperty("isGranted").GetBoolean().Should().BeFalse();

        await Set(org, myToken, CustomerConsentTypes.DataProcessing, false);

        (await StoredCustomerAsync(org, other.Id)).IsActive.Should().BeTrue();
        (await StoredCustomerAsync(org, mine.Id)).IsActive.Should().BeFalse();
        var otherRead = await Get(org, otherToken);
        Item(otherRead, CustomerConsentTypes.Marketing).GetProperty("isGranted").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task El_token_de_otro_centro_da_403()
    {
        var (_, _, token) = await CustomerAsync();

        var result = await Get(TestData.OrgA, token);

        result.Status.Should().Be(HttpStatusCode.Forbidden);
        result.ErrorCode.Should().Be(ErrorCodes.OrgTenantMismatch);
    }
}
