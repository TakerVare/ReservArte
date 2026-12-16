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

public class WahaWhatsAppSenderTests : IDisposable
{
    private static readonly Guid OrgConSesion = new("AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE");
    private static readonly Guid OrgSinSesion = new("11111111-2222-3333-4444-555555555555");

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
            new Organization { Id = OrgSinSesion, Name = "Sin sesión", Subdomain = "sinsesion" });
        context.OrganizationWhatsAppSettings.Add(new OrganizationWhatsAppSettings
        {
            OrganizationId = OrgConSesion,
            Provider = WhatsAppProviders.Waha,
            WahaSession = "centro-1",
        });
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

    /// <summary>Como el job de recordatorios: el tenant es el centro de la cita.</summary>
    private WahaWhatsAppSender BuildSender(FakeHandler handler, Guid? tenant = null)
    {
        var context = new AppDbContext(_dbOptions, new Tenant(tenant ?? OrgConSesion));
        var options = Microsoft.Extensions.Options.Options.Create(
            new WahaOptions { BaseUrl = "http://waha.local:3000/", ApiKey = "clave-de-prueba" });
        return new WahaWhatsAppSender(
            new HttpClient(handler), context, options, NullLogger<WahaWhatsAppSender>.Instance);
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
            WahaPayloads.SendTextBody("centro-1", "+34600123456", "Tu cita es mañana"));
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
    public async Task Un_centro_sin_sesion_falla_sin_llamar_a_WAHA()
    {
        var handler = new FakeHandler(HttpStatusCode.Created);

        var result = await BuildSender(handler).SendAsync(OrgSinSesion, Message());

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
            new HttpClient(handler), context,
            Microsoft.Extensions.Options.Options.Create(new WahaOptions { BaseUrl = "http://waha.local:3000/", ApiKey = "k" }),
            NullLogger<WahaWhatsAppSender>.Instance);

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
