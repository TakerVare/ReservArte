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
/// Historial de avisos paginado y filtrado (`1an3cktgm5y`, bloque `869d7f6aa`) sobre SQLite en
/// memoria: filtros, rango semiabierto, orden, límites de página, carga de la cita con su clienta,
/// lectura sin seguimiento y aislamiento por centro. Tests de aceptación escritos por Claude (H-69):
/// el implementador no los modifica.
/// </summary>
public class ReminderLogsPageTests : IDisposable
{
    private static readonly Guid OrgA = new("AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE");
    private static readonly Guid OrgB = new("11111111-2222-3333-4444-555555555555");

    private const int Ana = 1;      // empleada del centro A
    private const int Carmen = 2;   // clienta del centro A
    private const int Diana = 3;    // empleada del centro B
    private const int Sofia = 4;    // clienta del centro B

    private const int CitaA = 1;
    private const int CitaB = 2;
    private const int RecordatorioA = 1;
    private const int RecordatorioB = 2;

    private static readonly DateTime Base = new(2031, 5, 10, 8, 0, 0, DateTimeKind.Utc);

    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;

    public ReminderLogsPageTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;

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

        foreach (var (id, org, email, rol) in new[]
                 {
                     (Ana, OrgA, "ana@orga.com", Roles.Employee),
                     (Carmen, OrgA, "carmen@orga.com", Roles.Customer),
                     (Diana, OrgB, "diana@orgb.com", Roles.Employee),
                     (Sofia, OrgB, "sofia@orgb.com", Roles.Customer),
                 })
        {
            context.Users.Add(new User
            {
                Id = id,
                OrganizationId = org,
                FirstName = "N",
                LastName = "A",
                Email = email,
                NormalizedEmail = email.ToUpperInvariant(),
                UserName = email,
                NormalizedUserName = email.ToUpperInvariant(),
                Rol = rol,
                SecurityStamp = Guid.NewGuid().ToString(),
            });
        }

        context.Employees.AddRange(
            new Employee { Id = Ana, OrganizationId = OrgA, FirstName = "Ana", LastName = "A", Email = "ana@orga.com" },
            new Employee { Id = Diana, OrganizationId = OrgB, FirstName = "Diana", LastName = "B", Email = "diana@orgb.com" });

        context.Customers.AddRange(
            new Customer { Id = Carmen, OrganizationId = OrgA, FirstName = "Carmen", LastName = "Ruiz", Email = "carmen@orga.com" },
            new Customer { Id = Sofia, OrganizationId = OrgB, FirstName = "Sofía", LastName = "Gil", Email = "sofia@orgb.com" });

        context.Appointments.AddRange(
            NewAppointment(CitaA, OrgA, Carmen, Ana),
            NewAppointment(CitaB, OrgB, Sofia, Diana));

        context.MessageTemplates.AddRange(
            new MessageTemplate
            {
                Id = 1,
                OrganizationId = OrgA,
                Name = "Email A",
                Type = MessageTemplateTypes.EmailReminder,
                Subject = "Recordatorio",
                Body = "Hola {{customerName}}",
            },
            new MessageTemplate
            {
                Id = 2,
                OrganizationId = OrgB,
                Name = "Email B",
                Type = MessageTemplateTypes.EmailReminder,
                Subject = "Recordatorio",
                Body = "Hola {{customerName}}",
            });

        context.ReminderConfigurations.AddRange(
            new ReminderConfiguration
            {
                Id = RecordatorioA,
                OrganizationId = OrgA,
                ReminderOrder = 1,
                HoursBeforeAppointment = 24,
                Channel = ReminderChannels.Both,
                IsActive = true,
                MessageTemplateId = 1,
            },
            new ReminderConfiguration
            {
                Id = RecordatorioB,
                OrganizationId = OrgB,
                ReminderOrder = 1,
                HoursBeforeAppointment = 24,
                Channel = ReminderChannels.Email,
                IsActive = true,
                MessageTemplateId = 2,
            });

        context.SaveChanges();
    }

    private static Appointment NewAppointment(int id, Guid org, int customerId, int employeeId) => new()
    {
        Id = id,
        OrganizationId = org,
        CustomerId = customerId,
        EmployeeId = employeeId,
        AppointmentDate = new DateOnly(2031, 5, 20),
        StartTime = new TimeOnly(10, 0),
        EndTime = new TimeOnly(10, 45),
        Status = AppointmentStatuses.Confirmed,
        TotalPrice = 25m,
        IsActive = true,
    };

    /// <summary>
    /// Siembra avisos sin tenant, como un seeder. El índice único (cita, recordatorio, canal) solo
    /// admite un aviso por canal y cita, así que cada aviso usa su propia cita del centro.
    /// </summary>
    private void SeedLogs(params (int Id, Guid Org, string Channel, string Status, DateTime CreatedAt)[] logs)
    {
        using var context = CreateContext(organizationId: null);
        foreach (var l in logs)
        {
            var appointmentId = 100 + l.Id;
            var appointment = NewAppointment(
                appointmentId, l.Org, l.Org == OrgA ? Carmen : Sofia, l.Org == OrgA ? Ana : Diana);
            context.Appointments.Add(appointment);
            context.ReminderLogs.Add(new ReminderLog
            {
                Id = l.Id,
                OrganizationId = l.Org,
                AppointmentId = appointmentId,
                ReminderConfigurationId = l.Org == OrgA ? RecordatorioA : RecordatorioB,
                Channel = l.Channel,
                Status = l.Status,
                CreatedAt = l.CreatedAt,
            });
        }

        context.SaveChanges();
    }

    private const string Email = ReminderChannels.Email;
    private const string WhatsApp = ReminderChannels.WhatsApp;
    private const string Sent = ReminderLogStatuses.Sent;
    private const string Failed = ReminderLogStatuses.Failed;
    private const string Pending = ReminderLogStatuses.Pending;

    [Fact]
    public async Task Devuelve_del_mas_reciente_al_mas_antiguo_y_a_igual_fecha_por_id_descendente()
    {
        SeedLogs(
            (1, OrgA, Email, Sent, Base),
            (2, OrgA, Email, Sent, Base.AddHours(2)),
            (3, OrgA, WhatsApp, Sent, Base.AddHours(1)),
            (4, OrgA, Email, Failed, Base.AddHours(2)));

        using var context = CreateContext(OrgA);
        var page = await CreateRepository(context, OrgA).GetLogsPageAsync(null, null, null, null, 1, 10);

        page.Items.Select(l => l.Id).Should().Equal(4, 2, 3, 1);
        page.TotalCount.Should().Be(4);
    }

    [Fact]
    public async Task Filtra_por_estado_y_por_canal_a_la_vez()
    {
        SeedLogs(
            (1, OrgA, Email, Sent, Base),
            (2, OrgA, WhatsApp, Sent, Base.AddMinutes(1)),
            (3, OrgA, Email, Failed, Base.AddMinutes(2)),
            (4, OrgA, Email, Sent, Base.AddMinutes(3)));

        using var context = CreateContext(OrgA);
        var repository = CreateRepository(context, OrgA);

        (await repository.GetLogsPageAsync(Sent, Email, null, null, 1, 10)).Items.Select(l => l.Id)
            .Should().Equal(4, 1);
        (await repository.GetLogsPageAsync(Sent, null, null, null, 1, 10)).Items.Select(l => l.Id)
            .Should().Equal(4, 2, 1);
        (await repository.GetLogsPageAsync(null, Email, null, null, 1, 10)).Items.Select(l => l.Id)
            .Should().Equal(4, 3, 1);
        (await repository.GetLogsPageAsync(Pending, null, null, null, 1, 10)).TotalCount
            .Should().Be(0);
    }

    [Fact]
    public async Task El_rango_de_fechas_es_semiabierto_incluye_el_inicio_y_excluye_el_fin()
    {
        SeedLogs(
            (1, OrgA, Email, Sent, Base.AddMinutes(-1)),
            (2, OrgA, Email, Sent, Base),
            (3, OrgA, Email, Sent, Base.AddHours(1)),
            (4, OrgA, Email, Sent, Base.AddHours(2)));

        using var context = CreateContext(OrgA);
        var repository = CreateRepository(context, OrgA);

        (await repository.GetLogsPageAsync(null, null, Base, Base.AddHours(2), 1, 10)).Items.Select(l => l.Id)
            .Should().Equal(3, 2);
        (await repository.GetLogsPageAsync(null, null, Base.AddHours(1), null, 1, 10)).Items.Select(l => l.Id)
            .Should().Equal(4, 3);
        (await repository.GetLogsPageAsync(null, null, null, Base, 1, 10)).Items.Select(l => l.Id)
            .Should().Equal(1);
    }

    [Fact]
    public async Task Pagina_con_el_total_de_coincidencias_y_no_el_de_la_pagina()
    {
        SeedLogs(
            (1, OrgA, Email, Sent, Base),
            (2, OrgA, Email, Sent, Base.AddMinutes(1)),
            (3, OrgA, Email, Sent, Base.AddMinutes(2)),
            (4, OrgA, Email, Sent, Base.AddMinutes(3)),
            (5, OrgA, Email, Sent, Base.AddMinutes(4)));

        using var context = CreateContext(OrgA);
        var page = await CreateRepository(context, OrgA).GetLogsPageAsync(null, null, null, null, 2, 2);

        page.Items.Select(l => l.Id).Should().Equal(3, 2);
        page.TotalCount.Should().Be(5);
        page.Page.Should().Be(2);
        page.PageSize.Should().Be(2);
        page.TotalPages.Should().Be(3);
    }

    [Theory]
    [InlineData(0, 10, 1, 10)]
    [InlineData(-3, 10, 1, 10)]
    [InlineData(1, 0, 1, 1)]
    [InlineData(1, -5, 1, 1)]
    [InlineData(1, 100, 1, 100)]
    [InlineData(1, 101, 1, 100)]
    [InlineData(1, 5000, 1, 100)]
    public async Task La_pagina_minima_es_1_y_el_tamano_va_de_1_a_100(
        int page, int pageSize, int expectedPage, int expectedPageSize)
    {
        SeedLogs((1, OrgA, Email, Sent, Base), (2, OrgA, Email, Sent, Base.AddMinutes(1)));

        using var context = CreateContext(OrgA);
        var result = await CreateRepository(context, OrgA).GetLogsPageAsync(null, null, null, null, page, pageSize);

        result.Page.Should().Be(expectedPage);
        result.PageSize.Should().Be(expectedPageSize);
        result.Items.Should().HaveCount(Math.Min(2, expectedPageSize));
    }

    [Fact]
    public async Task Trae_la_cita_con_su_clienta_y_no_deja_entidades_en_seguimiento()
    {
        SeedLogs((1, OrgA, Email, Sent, Base));

        using var context = CreateContext(OrgA);
        var page = await CreateRepository(context, OrgA).GetLogsPageAsync(null, null, null, null, 1, 10);

        var log = page.Items.Should().ContainSingle().Subject;
        log.Appointment.Should().NotBeNull();
        log.Appointment.Customer.Should().NotBeNull();
        log.Appointment.Customer.FirstName.Should().Be("Carmen");
        context.ChangeTracker.Entries().Should().BeEmpty("la lectura es sin seguimiento");
    }

    [Fact]
    public async Task No_devuelve_los_avisos_de_otro_centro()
    {
        SeedLogs(
            (1, OrgA, Email, Sent, Base),
            (2, OrgB, Email, Sent, Base.AddMinutes(1)),
            (3, OrgB, Email, Failed, Base.AddMinutes(2)));

        using var contextA = CreateContext(OrgA);
        var pageA = await CreateRepository(contextA, OrgA).GetLogsPageAsync(null, null, null, null, 1, 10);
        pageA.Items.Select(l => l.Id).Should().Equal(1);
        pageA.TotalCount.Should().Be(1);

        using var contextB = CreateContext(OrgB);
        var pageB = await CreateRepository(contextB, OrgB).GetLogsPageAsync(null, null, null, null, 1, 10);
        pageB.Items.Select(l => l.Id).Should().Equal(3, 2);
    }

    [Fact]
    public async Task Sin_organizacion_resuelta_no_devuelve_nada()
    {
        SeedLogs((1, OrgA, Email, Sent, Base));

        using var context = CreateContext(organizationId: null);
        var page = await CreateRepository(context, organizationId: null).GetLogsPageAsync(null, null, null, null, 1, 10);

        page.Items.Should().BeEmpty();
        page.TotalCount.Should().Be(0);
    }
}
