using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Persistence;

namespace ReservArte.IntegrationTests.Infrastructure;

/// <summary>
/// Servidores de WAHA por centro (`1an3ckth3vv`, A2): un servidor WAHA Core por centro, asignado
/// por el operador en <c>WhatsApp:Waha:Servers:{organizationId}</c>. La configuración tiene que
/// existir antes de crear la API, así que hay un grupo de centros con id fijo, cada uno con su
/// servidor (<c>http://waha-N.test:3000</c>, clave <c>clave-N</c>); cada test toma el siguiente
/// libre con <see cref="CreateCentreWithServerAsync"/>. Un centro creado con
/// <c>CreateOrganizationAsync</c> no tiene servidor.
/// </summary>
public static class WahaServers
{
    private const int PoolSize = 60;
    private static int _next = -1;

    private static readonly Guid[] Pool = Enumerable.Range(1, PoolSize)
        .Select(i => Guid.Parse($"0a5e0000-0000-4000-8000-{i:D12}"))
        .ToArray();

    public static string UrlOf(int index) => $"http://waha-{index}.test:3000";

    public static string KeyOf(int index) => $"clave-{index}";

    /// <summary>Asigna en la configuración un servidor a cada centro del grupo.</summary>
    public static void Configure(IWebHostBuilder builder)
    {
        for (var i = 0; i < PoolSize; i++)
        {
            builder.UseSetting($"WhatsApp:Waha:Servers:{Pool[i]}:BaseUrl", UrlOf(i + 1));
            builder.UseSetting($"WhatsApp:Waha:Servers:{Pool[i]}:ApiKey", KeyOf(i + 1));
        }
    }

    /// <summary>Centro nuevo con servidor de WAHA asignado: su id, la URL y la clave del servidor.</summary>
    public static async Task<(Guid Org, string Url, string Key)> CreateCentreWithServerAsync(this ApiFactory factory)
    {
        var index = Interlocked.Increment(ref _next);
        if (index >= PoolSize)
        {
            throw new InvalidOperationException("Se ha agotado el grupo de centros con servidor de WAHA: amplía PoolSize.");
        }

        var id = Pool[index];
        await using var scope = factory.CreateTenantScope(id);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Organizations.Add(new Organization
        {
            Id = id,
            Name = $"Centro WAHA {index + 1}",
            Subdomain = $"waha{index + 1}x{Guid.NewGuid():N}"[..30],
            Email = $"waha{index + 1}@centro.test",
        });
        await db.SaveChangesAsync();
        return (id, UrlOf(index + 1), KeyOf(index + 1));
    }
}
