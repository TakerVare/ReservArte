using System.Net;
using System.Text;
using AwesomeAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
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

        public HttpRequestMessage? Request { get; private set; }

        public string? RequestBody { get; private set; }

        public int Calls { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Request = request;
            RequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(_status)
            {
                Content = new StringContent(_responseBody, Encoding.UTF8, "application/json"),
            };
        }
    }

    private WahaWhatsAppSender BuildSender(FakeHandler handler)
    {
        var context = new AppDbContext(_dbOptions);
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
}
