using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using ReservArte.IntegrationTests.Infrastructure;

namespace ReservArte.IntegrationTests;

/// <summary>Cabeceras de seguridad de la API (vol. 2 §9.1.1).</summary>
[Collection(ApiCollection.Name)]
public class SecurityHeadersTests(ApiFactory factory)
{
    private const string Hsts = "Strict-Transport-Security";

    // HSTS no se emite para localhost (ExcludedHosts por defecto): se usa un host real.
    private static readonly WebApplicationFactoryClientOptions HttpsOptions = new()
    {
        BaseAddress = new Uri("https://api.reservarte.test"),
        AllowAutoRedirect = false,
    };

    [Fact]
    public async Task Fuera_de_Development_la_API_envia_HSTS_con_un_ano_de_max_age()
    {
        await using var production = factory.WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            // Lo que exige Production: tenant por subdominio.
            b.UseSetting("MultiTenant:ResolutionStrategy", "Subdomain");
            b.UseSetting("MultiTenant:BaseDomain", "reservarte.test");
            b.UseSetting("MultiTenant:DefaultOrganizationId", string.Empty);
            b.UseSetting("Hangfire:Storage:Provider", "PostgreSql");
            b.UseSetting("LegalDocuments:TermsVersion", "test");
            b.UseSetting("LegalDocuments:PrivacyVersion", "test");
            b.UseSetting("App:FrontendBaseUrl", "https://app.reservarte.test");
        });
        using var client = production.CreateClient(HttpsOptions);

        var response = await client.GetAsync("/health");

        response.Headers.TryGetValues(Hsts, out var values).Should().BeTrue();
        values!.Single().Should().Contain("max-age=31536000").And.Contain("includeSubDomains");
    }

    [Fact]
    public async Task En_Development_la_API_no_envia_HSTS()
    {
        using var client = factory.CreateClient(HttpsOptions);

        var response = await client.GetAsync("/health");

        response.Headers.Contains(Hsts).Should().BeFalse();
    }
}
