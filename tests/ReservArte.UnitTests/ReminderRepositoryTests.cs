using AwesomeAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ReservArte.Domain.Entities;
using ReservArte.Domain.Interfaces;
using ReservArte.Infrastructure.Persistence;
using ReservArte.Infrastructure.Persistence.Repositories;
using Xunit;

namespace ReservArte.UnitTests;

/// <summary>
/// Lecturas de la configuración de recordatorios (F4c, `869d7f6aa`) sobre SQLite en memoria:
/// filtro por centro, orden, plantilla incluida y seguimiento de EF.
/// </summary>
public class ReminderRepositoryTests : IDisposable
{
    private static readonly Guid OrgA = new("AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE");
    private static readonly Guid OrgB = new("11111111-2222-3333-4444-555555555555");

    private const int ReminderA1 = 1;
    private const int ReminderA2 = 2;
    private const int ReminderB1 = 3;
    private const int ReminderInactive = 4;

    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;

    public ReminderRepositoryTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = CreateContext(organizationId: null);
        context.Database.EnsureCreated();
        Seed(context);
    }

    public void Dispose() => _connection.Dispose();

    private sealed class Tenant : ICurrentOrganizationService
    {
        public Tenant(Guid? organizationId) => OrganizationId = organizationId;

        public Guid? OrganizationId { get; private set; }

        public bool IsResolved => OrganizationId.HasValue;

        public void SetOrganization(Guid organizationId) => OrganizationId = organizationId;
    }

    private AppDbContext CreateContext(Guid? organizationId) => new(_options, new Tenant(organizationId));

    private static ReminderRepository CreateRepository(AppDbContext context, Guid? organizationId) =>
        new(context, new Tenant(organizationId));

    private static void Seed(AppDbContext context)
    {
        context.Organizations.AddRange(
            new Organization { Id = OrgA, Name = "More Than Brows", Subdomain = "morethanbrows" },
            new Organization { Id = OrgB, Name = "Otro Centro", Subdomain = "otrocentro" });

        // Templates de mensaje
        context.MessageTemplates.AddRange(
            new MessageTemplate
            {
                Id = 1,
                OrganizationId = OrgA,
                Name = "Recordatorio por email",
                Type = MessageTemplateTypes.EmailReminder,
                Subject = "Recordatorio de cita",
                Body = "Hola {{customerName}}, recuerda tu cita del {{appointmentDate}}",
            },
            new MessageTemplate
            {
                Id = 2,
                OrganizationId = OrgA,
                Name = "Recordatorio por WhatsApp",
                Type = MessageTemplateTypes.WhatsAppReminder,
                Body = "Hola {{customerName}}, recuerda tu cita del {{appointmentDate}}",
            },
            new MessageTemplate
            {
                Id = 3,
                OrganizationId = OrgB,
                Name = "Recordatorio otro centro",
                Type = MessageTemplateTypes.EmailReminder,
                Subject = "Recordatorio",
                Body = "Recordatorio de cita",
            });

        // Configuraciones de recordatorio
        context.ReminderConfigurations.AddRange(
            new ReminderConfiguration
            {
                Id = ReminderA1,
                OrganizationId = OrgA,
                ReminderOrder = 1,
                HoursBeforeAppointment = 48,
                Channel = ReminderChannels.Email,
                IsActive = true,
                MessageTemplateId = 1,
            },
            new ReminderConfiguration
            {
                Id = ReminderA2,
                OrganizationId = OrgA,
                ReminderOrder = 2,
                HoursBeforeAppointment = 2,
                Channel = ReminderChannels.WhatsApp,
                IsActive = true,
                MessageTemplateId = 2,
            },
            new ReminderConfiguration
            {
                Id = ReminderB1,
                OrganizationId = OrgB,
                ReminderOrder = 1,
                HoursBeforeAppointment = 24,
                Channel = ReminderChannels.Email,
                IsActive = true,
                MessageTemplateId = 3,
            },
            new ReminderConfiguration
            {
                Id = ReminderInactive,
                OrganizationId = OrgA,
                ReminderOrder = 3,
                HoursBeforeAppointment = 1,
                Channel = ReminderChannels.Both,
                IsActive = false, // Inactivo
                MessageTemplateId = 1,
            });

        context.SaveChanges();
    }

    [Fact]
    public async Task GetConfigurations_devuelve_activos_e_inactivos_por_orden_con_la_plantilla()
    {
        using var context = CreateContext(OrgA);
        var repository = CreateRepository(context, OrgA);

        var result = await repository.GetConfigurationsAsync();

        result.Select(r => r.Id).Should().Equal(ReminderA1, ReminderA2, ReminderInactive);
        result.Select(r => r.MessageTemplate.Name).Should()
            .Equal("Recordatorio por email", "Recordatorio por WhatsApp", "Recordatorio por email");
        context.ChangeTracker.Entries().Should().BeEmpty("la lectura es sin seguimiento");
    }

    [Fact]
    public async Task GetConfigurations_no_devuelve_los_de_otro_centro()
    {
        using var context = CreateContext(OrgB);
        var repository = CreateRepository(context, OrgB);

        var result = await repository.GetConfigurationsAsync();

        result.Select(r => r.Id).Should().Equal(ReminderB1);
    }

    [Fact]
    public async Task GetConfigurationForUpdate_devuelve_null_si_es_de_otro_centro()
    {
        using var context = CreateContext(OrgA);
        var repository = CreateRepository(context, OrgA);

        (await repository.GetConfigurationForUpdateAsync(ReminderB1)).Should().BeNull();
    }

    [Fact]
    public async Task GetConfigurationForUpdate_devuelve_la_entidad_con_seguimiento()
    {
        using var context = CreateContext(OrgA);
        var repository = CreateRepository(context, OrgA);

        var result = await repository.GetConfigurationForUpdateAsync(ReminderA1);

        result.Should().NotBeNull();
        result!.Id.Should().Be(ReminderA1);
        context.Entry(result).State.Should().Be(EntityState.Unchanged);
    }

    [Fact]
    public async Task Sin_organizacion_resuelta_no_devuelve_nada()
    {
        using var context = CreateContext(organizationId: null);
        var repository = CreateRepository(context, organizationId: null);

        (await repository.GetConfigurationsAsync()).Should().BeEmpty();
        (await repository.GetConfigurationForUpdateAsync(ReminderA1)).Should().BeNull();
    }
}
