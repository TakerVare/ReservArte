using System.Net;
using System.Text;
using AwesomeAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Domain.Interfaces;
using ReservArte.Infrastructure.Options;
using ReservArte.Infrastructure.Persistence;
using ReservArte.Infrastructure.Services.WhatsApp;
using Xunit;

namespace ReservArte.UnitTests;

/// <summary>
/// Remitente de WAHA (H-51). Desde `1an3ckth3vv` (A2) cada centro tiene su servidor WAHA Core,
/// asignado por el operador en <c>WhatsApp:Waha:Servers</c> (<see cref="IWahaServerResolver"/>), y la
/// sesión es siempre <c>default</c>: la guardada en la fila no se usa. Tests de aceptación escritos por
/// Claude (H-69): no se modifican.
/// </summary>
public class WahaWhatsAppSenderTests : IDisposable
{
    private static readonly Guid OrgConSesion = new("AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE");
    private static readonly Guid OrgSinSesion = new("11111111-2222-3333-4444-555555555555");
    private static readonly Guid OrgSinServidor = new("22222222-3333-4444-5555-666666666666");
    private static readonly Guid OrgOtroServidor = new("33333333-4444-5555-6666-777777777777");

    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _dbOptions;

    public WahaWhatsAppSenderTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _dbOptions = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;

        using var context = AppDbContext.ForSystem(_dbOptions, "tests: preparar datos de WhatsApp");
        context.Database.EnsureCreated();
        context.Organizations.AddRange(
            new Organization { Id = OrgConSesion, Name = "Con sesión", Subdomain = "consesion" },
            new Organization { Id = OrgSinSesion, Name = "Sin sesión", Subdomain = "sinsesion" },
            new Organization { Id = OrgSinServidor, Name = "Sin servidor", Subdomain = "sinservidor" },
            new Organization { Id = OrgOtroServidor, Name = "Otro servidor", Subdomain = "otroservidor" });
        context.OrganizationWhatsAppSettings.AddRange(
            // La sesión guardada (anterior a A2, aquí con intento de inyección) no se usa.
            new OrganizationWhatsAppSettings
            {
                OrganizationId = OrgConSesion,
                Provider = WhatsAppProviders.Waha,
                WahaSession = "../api/sessions?x=",
            },
            new OrganizationWhatsAppSettings { OrganizationId = OrgSinServidor, Provider = WhatsAppProviders.Waha },
            new OrganizationWhatsAppSettings { OrganizationId = OrgOtroServidor, Provider = WhatsAppProviders.Waha });
        context.SaveChanges();
    }

    public void Dispose() => _connection.Dispose();

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string _responseBody;

        public FakeHandler(HttpStatusCode status, string responseBody = "{}")
        {
            _status = status;
            _responseBody = responseBody;
        }

        /// <summary>Si se fija, se lanza en vez de responder (red caída, timeout o cancelación).</summary>
        public Exception? Throw { get; init; }

        /// <summary>Se ejecuta justo antes de lanzar (p. ej., cancelar el token del llamador en pleno envío).</summary>
        public Action? BeforeThrow { get; init; }

        public HttpRequestMessage? Request { get; private set; }

        public string? RequestBody { get; private set; }

        public int Calls { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Request = request;
            RequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            if (Throw is not null)
            {
                BeforeThrow?.Invoke();
                throw Throw;
            }

            return new HttpResponseMessage(_status)
            {
                Content = new StringContent(_responseBody, Encoding.UTF8, "application/json"),
            };
        }
    }

    private sealed class Tenant(Guid? organizationId) : ICurrentOrganizationService
    {
        public Guid? OrganizationId { get; private set; } = organizationId;

        public bool IsResolved => OrganizationId.HasValue;

        public void SetOrganization(Guid organizationId) => OrganizationId = organizationId;
    }

    /// <summary>Servidores asignados por el operador: uno por centro (OrgSinServidor no tiene).</summary>
    private static IWahaServerResolver Servers() =>
        new WahaServerResolver(Microsoft.Extensions.Options.Options.Create(new WahaOptions
        {
            Servers = new Dictionary<string, WahaServerOptions>
            {
                [OrgConSesion.ToString()] = new() { BaseUrl = "http://waha.local:3000/", ApiKey = "clave-de-prueba" },
                [OrgSinSesion.ToString()] = new() { BaseUrl = "http://waha-sin-fila.local:3000", ApiKey = "clave-sin-fila" },
                [OrgOtroServidor.ToString()] = new() { BaseUrl = "http://waha-otro.local:3000", ApiKey = "clave-otro" },
            },
        }));

    /// <summary>Como el job de recordatorios: el tenant es el centro de la cita.</summary>
    private WahaWhatsAppSender BuildSender(FakeHandler handler, Guid? tenant = null)
    {
        var context = new AppDbContext(_dbOptions, new Tenant(tenant ?? OrgConSesion));
        return new WahaWhatsAppSender(
            new HttpClient(handler), context, Servers(), NullLogger<WahaWhatsAppSender>.Instance);
    }

    private static WhatsAppMessage Message() =>
        new("+34600123456", "Tu cita es mañana", null, Array.Empty<string>());

    [Fact]
    public async Task Envia_a_sendText_con_la_cabecera_y_el_cuerpo_de_WahaPayloads()
    {
        var handler = new FakeHandler(HttpStatusCode.Created, "{\"id\":\"true_34600123456@c.us_ABC\"}");

        var result = await BuildSender(handler).SendAsync(OrgConSesion, Message());

        result.Success.Should().BeTrue();
        handler.Request!.Method.Should().Be(HttpMethod.Post);
        handler.Request.RequestUri!.ToString().Should().Be("http://waha.local:3000/api/sendText");
        handler.Request.Headers.GetValues("X-Api-Key").Should().ContainSingle().Which.Should().Be("clave-de-prueba");
        handler.RequestBody.Should().Be(
            WahaPayloads.SendTextBody("default", "+34600123456", "Tu cita es mañana"));
        WahaOptions.DefaultSession.Should().Be("default");
    }

    [Fact]
    public async Task Cada_centro_envia_por_su_servidor_con_su_clave()
    {
        var handler = new FakeHandler(HttpStatusCode.Created, "{\"id\":\"x\"}");

        var result = await BuildSender(handler, tenant: OrgOtroServidor).SendAsync(OrgOtroServidor, Message());

        result.Success.Should().BeTrue();
        handler.Request!.RequestUri!.ToString().Should().Be("http://waha-otro.local:3000/api/sendText");
        handler.Request.Headers.GetValues("X-Api-Key").Should().ContainSingle().Which.Should().Be("clave-otro");
        handler.RequestBody.Should().Be(WahaPayloads.SendTextBody("default", "+34600123456", "Tu cita es mañana"));
    }

    [Fact]
    public async Task Un_centro_en_WAHA_sin_servidor_asignado_falla_sin_llamar_a_nada()
    {
        var handler = new FakeHandler(HttpStatusCode.Created);

        var result = await BuildSender(handler, tenant: OrgSinServidor).SendAsync(OrgSinServidor, Message());

        result.Success.Should().BeFalse();
        result.Error.Should().NotBeNullOrWhiteSpace();
        handler.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Con_exito_devuelve_el_id_del_mensaje()
    {
        var handler = new FakeHandler(HttpStatusCode.Created, "{\"id\":\"true_34600123456@c.us_ABC\"}");

        var result = await BuildSender(handler).SendAsync(OrgConSesion, Message());

        result.Success.Should().BeTrue();
        result.ExternalMessageId.Should().Be("true_34600123456@c.us_ABC");
        result.Error.Should().BeNull();
    }

    [Fact]
    public async Task Un_500_devuelve_fallo_sin_lanzar()
    {
        var handler = new FakeHandler(HttpStatusCode.InternalServerError);

        var result = await BuildSender(handler).SendAsync(OrgConSesion, Message());

        result.Success.Should().BeFalse();
        result.ExternalMessageId.Should().BeNull();
        result.Error.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Un_centro_sin_WAHA_falla_sin_llamar_aunque_tenga_servidor()
    {
        // OrgSinSesion tiene servidor asignado pero no ha elegido WAHA (sin fila).
        var handler = new FakeHandler(HttpStatusCode.Created);

        var result = await BuildSender(handler, tenant: OrgSinSesion).SendAsync(OrgSinSesion, Message());

        result.Success.Should().BeFalse();
        result.Error.Should().NotBeNullOrWhiteSpace();
        handler.Calls.Should().Be(0);
    }

    [Fact]
    public async Task No_lee_la_sesion_de_otro_centro()
    {
        // El job fijó el tenant de otra cita: pedir el envío del centro con sesión no debe verla.
        var handler = new FakeHandler(HttpStatusCode.Created);

        var result = await BuildSender(handler, tenant: OrgSinSesion).SendAsync(OrgConSesion, Message());

        result.Success.Should().BeFalse();
        handler.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Sin_tenant_falla_sin_llamar_a_WAHA()
    {
        var handler = new FakeHandler(HttpStatusCode.Created);
        var context = new AppDbContext(_dbOptions, new Tenant(null));
        var sender = new WahaWhatsAppSender(
            new HttpClient(handler), context, Servers(), NullLogger<WahaWhatsAppSender>.Instance);

        var result = await sender.SendAsync(OrgConSesion, Message());

        result.Success.Should().BeFalse();
        handler.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Un_error_de_red_o_un_timeout_devuelven_fallo_sin_lanzar()
    {
        foreach (var error in new Exception[] { new HttpRequestException("sin red"), new TaskCanceledException("timeout") })
        {
            var handler = new FakeHandler(HttpStatusCode.Created) { Throw = error };

            var result = await BuildSender(handler).SendAsync(OrgConSesion, Message());

            result.Success.Should().BeFalse();
            result.Error.Should().NotBeNullOrWhiteSpace();
        }
    }

    [Fact]
    public async Task La_cancelacion_del_llamador_se_relanza()
    {
        using var cts = new CancellationTokenSource();
        var handler = new FakeHandler(HttpStatusCode.Created)
        {
            Throw = new TaskCanceledException("cancelada"),
            BeforeThrow = cts.Cancel,
        };

        var act = () => BuildSender(handler).SendAsync(OrgConSesion, Message(), cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
