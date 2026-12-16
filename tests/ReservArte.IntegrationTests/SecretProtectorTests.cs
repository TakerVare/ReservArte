using AwesomeAssertions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ReservArte.Application.Interfaces;
using ReservArte.Infrastructure.Persistence;
using ReservArte.Infrastructure.Services;
using ReservArte.IntegrationTests.Infrastructure;
using Xunit;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Data Protection con las claves en PostgreSQL (`1an3cktg5xg`, H-62): la API guarda sus claves en
/// <c>DataProtectionKeys</c>, y otra instancia con la misma base (como la EC2 rehecha) descifra lo
/// que cifró la primera.
/// </summary>
[Collection(ApiCollection.Name)]
public class SecretProtectorTests(ApiFactory factory)
{
    private const string Token = "EAAG-token-de-integracion-456";

    [Fact]
    public async Task La_API_guarda_sus_claves_en_la_base()
    {
        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ISecretProtector>().Protect(Token);

        await using var db = AppDbContext.ForSystem(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString()).Options,
            "tests: leer las claves de Data Protection");
        (await db.DataProtectionKeys.CountAsync()).Should().BeGreaterThan(0);
        (await db.DataProtectionKeys.Select(k => k.Xml).ToListAsync())
            .Should().OnlyContain(xml => xml != null && !xml.Contains(Token));
    }

    [Fact]
    public void Otra_instancia_con_la_misma_base_descifra_lo_que_cifro_la_API()
    {
        string protectedText;
        using (var scope = factory.Services.CreateScope())
        {
            protectedText = scope.ServiceProvider.GetRequiredService<ISecretProtector>().Protect(Token);
        }

        // Una instancia nueva: solo comparte la base y el nombre de aplicación, no la memoria.
        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(ConnectionString()));
        services.AddDataProtection().SetApplicationName("ReservArte").PersistKeysToDbContext<AppDbContext>();
        using var otra = services.BuildServiceProvider();

        new DataProtectionSecretProtector(otra.GetRequiredService<IDataProtectionProvider>())
            .Unprotect(protectedText).Should().Be(Token);
    }

    private string ConnectionString() =>
        factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("DefaultConnection")!;
}
