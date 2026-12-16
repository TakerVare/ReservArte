using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Persistence;
using ReservArte.IntegrationTests.Infrastructure;

namespace ReservArte.IntegrationTests;

/// <summary>Modelo de datos del WhatsApp por centro (H-51): aislamiento entre centros.</summary>
[Collection(ApiCollection.Name)]
public class OrganizationWhatsAppSettingsTests(ApiFactory factory)
{
    [Fact]
    public async Task La_configuracion_de_WhatsApp_se_guarda_y_otro_centro_no_la_ve()
    {
        var org = await factory.CreateOrganizationAsync();
        var other = await factory.CreateOrganizationAsync();
        var acceptedAt = DateTime.UtcNow;

        await using (var scope = factory.CreateTenantScope(org))
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.OrganizationWhatsAppSettings.Add(new OrganizationWhatsAppSettings
            {
                OrganizationId = org,
                Provider = WhatsAppProviders.Waha,
                WahaSession = "centro-a",
                WahaRiskAcceptedAt = acceptedAt,
                WahaRiskAcceptedByUserId = 7,
            });
            await db.SaveChangesAsync();
        }

        await using (var scope = factory.CreateTenantScope(org))
        {
            var rows = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
                .OrganizationWhatsAppSettings.AsNoTracking().ToListAsync();
            rows.Should().ContainSingle().Which.Should().BeEquivalentTo(new
            {
                Provider = WhatsAppProviders.Waha,
                WahaSession = "centro-a",
                WahaRiskAcceptedByUserId = (int?)7,
            });
        }

        await using (var scope = factory.CreateTenantScope(other))
        {
            (await scope.ServiceProvider.GetRequiredService<AppDbContext>()
                .OrganizationWhatsAppSettings.AsNoTracking().ToListAsync()).Should().BeEmpty();
        }
    }
}
