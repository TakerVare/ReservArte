using AwesomeAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Domain.Interfaces;
using ReservArte.Infrastructure.Persistence;
using ReservArte.Infrastructure.Services.WhatsApp;
using Xunit;

namespace ReservArte.UnitTests;

/// <summary>
/// Elección del remitente de WhatsApp según el proveedor del centro (`1an3cktg5xp`, H-51): el de su
/// fila, ninguno con <c>none</c> o sin fila, y nunca el de otro centro. Tests de aceptación escritos
/// por Claude (H-69): el implementador no los modifica.
/// </summary>
public class WhatsAppSenderResolverTests : IDisposable
{
    private static readonly Guid OrgMeta = new("AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE");
    private static readonly Guid OrgWaha = new("11111111-2222-3333-4444-555555555555");
    private static readonly Guid OrgNone = new("22222222-3333-4444-5555-666666666666");
    private static readonly Guid OrgSinFila = new("33333333-4444-5555-6666-777777777777");

    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _dbOptions;
    private readonly IWhatsAppSender _meta = new FakeSender(WhatsAppProviders.Meta);
    private readonly IWhatsAppSender _waha = new FakeSender(WhatsAppProviders.Waha);

    public WhatsAppSenderResolverTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _dbOptions = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;

        using var context = AppDbContext.ForSystem(_dbOptions, "tests: preparar datos de WhatsApp");
        context.Database.EnsureCreated();
        context.Organizations.AddRange(
            new Organization { Id = OrgMeta, Name = "Meta", Subdomain = "meta" },
            new Organization { Id = OrgWaha, Name = "WAHA", Subdomain = "waha" },
            new Organization { Id = OrgNone, Name = "Ninguno", Subdomain = "ninguno" },
            new Organization { Id = OrgSinFila, Name = "Sin fila", Subdomain = "sinfila" });
        context.OrganizationWhatsAppSettings.AddRange(
            new OrganizationWhatsAppSettings { OrganizationId = OrgMeta, Provider = WhatsAppProviders.Meta, MetaPhoneNumberId = "1065" },
            new OrganizationWhatsAppSettings { OrganizationId = OrgWaha, Provider = WhatsAppProviders.Waha, WahaSession = "centro-1" },
            new OrganizationWhatsAppSettings { OrganizationId = OrgNone, Provider = WhatsAppProviders.None });
        context.SaveChanges();
    }

    public void Dispose() => _connection.Dispose();

    private sealed class FakeSender(string provider) : IWhatsAppSender
    {
        public string Provider => provider;

        public Task<WhatsAppSendResult> SendAsync(Guid organizationId, WhatsAppMessage message, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("El resolutor no envía.");
    }

    private sealed class Tenant(Guid? organizationId) : ICurrentOrganizationService
    {
        public Guid? OrganizationId { get; private set; } = organizationId;

        public bool IsResolved => OrganizationId.HasValue;

        public void SetOrganization(Guid organizationId) => OrganizationId = organizationId;
    }

    private async Task<IWhatsAppSender?> ResolveFor(Guid? organizationId)
    {
        await using var context = new AppDbContext(_dbOptions, new Tenant(organizationId));
        var resolver = new WhatsAppSenderResolver(context, new[] { _waha, _meta });
        return await resolver.ResolveAsync();
    }

    [Fact]
    public async Task Un_centro_con_Meta_usa_el_remitente_de_Meta()
    {
        (await ResolveFor(OrgMeta)).Should().BeSameAs(_meta);
    }

    [Fact]
    public async Task Un_centro_con_WAHA_usa_el_remitente_de_WAHA()
    {
        (await ResolveFor(OrgWaha)).Should().BeSameAs(_waha);
    }

    [Fact]
    public async Task Un_centro_con_proveedor_none_no_tiene_remitente()
    {
        (await ResolveFor(OrgNone)).Should().BeNull();
    }

    [Fact]
    public async Task Un_centro_sin_fila_no_tiene_remitente_aunque_otros_centros_la_tengan()
    {
        (await ResolveFor(OrgSinFila)).Should().BeNull();
    }

    [Fact]
    public async Task Sin_centro_resuelto_no_hay_remitente()
    {
        (await ResolveFor(null)).Should().BeNull();
    }

    [Fact]
    public async Task Sin_remitente_registrado_para_el_proveedor_no_hay_remitente()
    {
        await using var context = new AppDbContext(_dbOptions, new Tenant(OrgMeta));
        var resolver = new WhatsAppSenderResolver(context, new[] { _waha });

        (await resolver.ResolveAsync()).Should().BeNull();
    }
}
