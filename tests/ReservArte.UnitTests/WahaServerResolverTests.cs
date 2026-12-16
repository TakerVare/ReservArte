using AwesomeAssertions;
using ReservArte.Infrastructure.Options;
using ReservArte.Infrastructure.Services.WhatsApp;
using Xunit;

namespace ReservArte.UnitTests;

/// <summary>
/// Servidor de WAHA de cada centro (`1an3ckth3vv`, A2): lo asigna el operador en
/// <c>WhatsApp:Waha:Servers:{organizationId}</c> (URL y clave); un centro sin entrada, o con la URL o
/// la clave vacías, no tiene servidor. Tests de aceptación escritos por Claude (H-69): no se modifican.
/// </summary>
public class WahaServerResolverTests
{
    private static readonly Guid OrgA = new("aaaaaaaa-0000-4000-8000-000000000001");
    private static readonly Guid OrgB = new("bbbbbbbb-0000-4000-8000-000000000002");

    private static WahaServerResolver Resolver(Dictionary<string, WahaServerOptions> servers) =>
        new(Microsoft.Extensions.Options.Options.Create(new WahaOptions { Servers = servers }));

    [Fact]
    public void Devuelve_la_URL_y_la_clave_del_centro()
    {
        var resolver = Resolver(new()
        {
            [OrgA.ToString()] = new() { BaseUrl = "http://waha-a:3000", ApiKey = "clave-a" },
            [OrgB.ToString()] = new() { BaseUrl = "http://waha-b:3000", ApiKey = "clave-b" },
        });

        resolver.For(OrgA).Should().Be(new WahaServer("http://waha-a:3000", "clave-a"));
        resolver.For(OrgB).Should().Be(new WahaServer("http://waha-b:3000", "clave-b"));
    }

    [Fact]
    public void Un_centro_sin_entrada_no_tiene_servidor()
    {
        var resolver = Resolver(new()
        {
            [OrgA.ToString()] = new() { BaseUrl = "http://waha-a:3000", ApiKey = "clave-a" },
        });

        resolver.For(OrgB).Should().BeNull();
        Resolver(new()).For(OrgA).Should().BeNull();
    }

    [Theory]
    [InlineData("", "clave")]
    [InlineData("  ", "clave")]
    [InlineData("http://waha-a:3000", "")]
    public void Sin_URL_o_sin_clave_no_hay_servidor(string url, string key)
    {
        var resolver = Resolver(new() { [OrgA.ToString()] = new() { BaseUrl = url, ApiKey = key } });

        resolver.For(OrgA).Should().BeNull();
    }

    [Fact]
    public void El_id_del_centro_vale_en_mayusculas_o_minusculas()
    {
        var resolver = Resolver(new()
        {
            [OrgA.ToString().ToUpperInvariant()] = new() { BaseUrl = "http://waha-a:3000", ApiKey = "clave-a" },
        });

        resolver.For(OrgA).Should().NotBeNull();
    }

    [Fact]
    public void La_sesion_es_siempre_default()
    {
        WahaOptions.DefaultSession.Should().Be("default");
    }
}
