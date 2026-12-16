using System.Net;
using System.Security.Cryptography;
using System.Text;
using AwesomeAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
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
/// Envío por la Cloud API de Meta (`1an3cktg5xm`, H-51) con un <see cref="HttpMessageHandler"/>
/// falso y SQLite en memoria: URL, cabecera y cuerpo de la plantilla, lectura del id y del error,
/// fallos sin llamar (sin plantilla, sin credenciales, otro proveedor, otro centro, token ilegible),
/// fallos de red sin lanzar y el token nunca en los registros ni en el error. Tests de aceptación
/// escritos por Claude (H-69): el implementador no los modifica.
/// </summary>
public class MetaWhatsAppSenderTests : IDisposable
{
    private static readonly Guid OrgA = new("AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE");
    private static readonly Guid OrgB = new("11111111-2222-3333-4444-555555555555");

    private const string Token = "EAAG-token-en-claro-123";
    private const string PhoneNumberId = "106540352242922";

    private static readonly WhatsAppMessage Mensaje = new(
        "+34600123456", "texto libre que Meta no usa", "recordatorio_cita", new[] { "Carmen", "10/05/2031", "10:00" });

    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly FakeHandler _handler = new();
    private readonly ListLogger _logger = new();

    public MetaWhatsAppSenderTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;

        using var context = AppDbContext.ForSystem(_options, "tests: preparar los centros");
        context.Database.EnsureCreated();
        context.Organizations.AddRange(
            new Organization { Id = OrgA, Name = "More Than Brows", Subdomain = "morethanbrows" },
            new Organization { Id = OrgB, Name = "Otro Centro", Subdomain = "otrocentro" });
        context.OrganizationWhatsAppSettings.AddRange(
            new OrganizationWhatsAppSettings
            {
                OrganizationId = OrgA,
                Provider = WhatsAppProviders.Meta,
                MetaPhoneNumberId = PhoneNumberId,
                MetaAccessTokenProtected = FakeProtector.Prefix + Token,
            },
            new OrganizationWhatsAppSettings
            {
                OrganizationId = OrgB,
                Provider = WhatsAppProviders.Meta,
                MetaPhoneNumberId = "999",
                MetaAccessTokenProtected = FakeProtector.Prefix + "token-del-otro-centro",
            });
        context.SaveChanges();
    }

    public void Dispose() => _connection.Dispose();

    // ---------- Piezas falsas ----------

    private sealed class Tenant(Guid? organizationId) : ICurrentOrganizationService
    {
        public Guid? OrganizationId { get; private set; } = organizationId;
        public bool IsResolved => OrganizationId.HasValue;
        public void SetOrganization(Guid organizationId) => OrganizationId = organizationId;
    }

    /// <summary>«Cifra» anteponiendo un prefijo; sin él, lanza como Data Protection con un texto manipulado.</summary>
    private sealed class FakeProtector : ISecretProtector
    {
        public const string Prefix = "protegido:";

        public string Protect(string plaintext) => Prefix + plaintext;

        public string Unprotect(string protectedText) =>
            protectedText.StartsWith(Prefix, StringComparison.Ordinal)
                ? protectedText[Prefix.Length..]
                : throw new CryptographicException("El texto protegido no es válido.");
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        public List<(HttpMethod Method, Uri? Uri, string? Authorization, string? MediaType, string Body)> Calls { get; } = new();
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public string ResponseBody { get; set; } = """{"messaging_product":"whatsapp","messages":[{"id":"wamid.HBgLMzQ2MDAxMjM0NTYVAgARGBI"}]}""";
        public bool ThrowNetworkError { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            Calls.Add((request.Method, request.RequestUri, request.Headers.Authorization?.ToString(),
                request.Content?.Headers.ContentType?.MediaType, body));
            if (ThrowNetworkError)
            {
                throw new HttpRequestException("No se pudo conectar con graph.facebook.com");
            }

            return new HttpResponseMessage(Status) { Content = new StringContent(ResponseBody, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class ListLogger : ILogger<MetaWhatsAppSender>
    {
        public List<string> Messages { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception) + " " + exception);
    }

    private MetaWhatsAppSender CreateSender(AppDbContext context, string graphVersion = "v21.0") =>
        new(context, new FakeProtector(), new HttpClient(_handler, disposeHandler: false),
            Options.Create(new MetaWhatsAppOptions { GraphVersion = graphVersion }), _logger);

    private AppDbContext ContextFor(Guid organizationId) => new(_options, new Tenant(organizationId));

    private void Update(Guid organizationId, Action<OrganizationWhatsAppSettings> change)
    {
        using var context = AppDbContext.ForSystem(_options, "tests: cambiar el WhatsApp de un centro");
        change(context.OrganizationWhatsAppSettings.Single(s => s.OrganizationId == organizationId));
        context.SaveChanges();
    }

    private void TokenNowhere(WhatsAppSendResult result)
    {
        (result.Error ?? "").Should().NotContain(Token);
        _logger.Messages.Should().NotContain(m => m.Contains(Token) || m.Contains(FakeProtector.Prefix));
    }

    // ---------- Envío correcto ----------

    [Fact]
    public void Provider_is_meta()
    {
        using var context = ContextFor(OrgA);
        CreateSender(context).Provider.Should().Be(WhatsAppProviders.Meta).And.Be("meta");
    }

    [Fact]
    public async Task Sends_the_template_to_the_graph_api_and_returns_the_message_id()
    {
        using var context = ContextFor(OrgA);

        var result = await CreateSender(context).SendAsync(OrgA, Mensaje);

        result.Success.Should().BeTrue();
        result.ExternalMessageId.Should().Be("wamid.HBgLMzQ2MDAxMjM0NTYVAgARGBI");
        result.Error.Should().BeNull();

        _handler.Calls.Should().ContainSingle();
        var call = _handler.Calls[0];
        call.Method.Should().Be(HttpMethod.Post);
        call.Uri.Should().Be(new Uri($"https://graph.facebook.com/v21.0/{PhoneNumberId}/messages"));
        call.Authorization.Should().Be($"Bearer {Token}");
        call.MediaType.Should().Be("application/json");
        call.Body.Should().Be(MetaPayloads.TemplateBody(Mensaje.ToPhoneE164, "recordatorio_cita", Mensaje.TemplateParameters));
        TokenNowhere(result);
    }

    [Fact]
    public async Task Uses_the_configured_graph_version()
    {
        using var context = ContextFor(OrgA);

        await CreateSender(context, graphVersion: "v22.0").SendAsync(OrgA, Mensaje);

        _handler.Calls.Single().Uri.Should().Be(new Uri($"https://graph.facebook.com/v22.0/{PhoneNumberId}/messages"));
    }

    // ---------- Respuestas de error: fallo con motivo, sin lanzar ----------

    [Fact]
    public async Task Meta_error_fails_with_metas_message()
    {
        _handler.Status = HttpStatusCode.BadRequest;
        _handler.ResponseBody = """{"error":{"message":"(#132001) Template name does not exist in the translation","type":"OAuthException","code":132001}}""";
        using var context = ContextFor(OrgA);

        var result = await CreateSender(context).SendAsync(OrgA, Mensaje);

        result.Success.Should().BeFalse();
        result.ExternalMessageId.Should().BeNull();
        result.Error.Should().Contain("(#132001) Template name does not exist in the translation");
        TokenNowhere(result);
    }

    [Fact]
    public async Task Http_error_without_a_meta_body_fails_with_the_status_code()
    {
        _handler.Status = HttpStatusCode.InternalServerError;
        _handler.ResponseBody = "<html>Bad gateway</html>";
        using var context = ContextFor(OrgA);

        var result = await CreateSender(context).SendAsync(OrgA, Mensaje);

        result.Success.Should().BeFalse();
        result.Error.Should().Contain("500");
        TokenNowhere(result);
    }

    [Fact]
    public async Task Success_status_without_a_message_id_is_a_failure()
    {
        _handler.ResponseBody = """{"messaging_product":"whatsapp","messages":[]}""";
        using var context = ContextFor(OrgA);

        var result = await CreateSender(context).SendAsync(OrgA, Mensaje);

        result.Success.Should().BeFalse();
        result.ExternalMessageId.Should().BeNull();
        result.Error.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Network_error_fails_without_throwing()
    {
        _handler.ThrowNetworkError = true;
        using var context = ContextFor(OrgA);

        var result = await CreateSender(context).SendAsync(OrgA, Mensaje);

        result.Success.Should().BeFalse();
        result.Error.Should().NotBeNullOrWhiteSpace();
        TokenNowhere(result);
    }

    // ---------- Fallos sin llamar a Meta ----------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Without_a_template_fails_without_calling(string? templateName)
    {
        using var context = ContextFor(OrgA);

        var result = await CreateSender(context).SendAsync(OrgA, Mensaje with { TemplateName = templateName });

        result.Success.Should().BeFalse();
        result.Error.Should().NotBeNullOrWhiteSpace();
        _handler.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Centre_without_whatsapp_settings_fails_without_calling()
    {
        using (var system = AppDbContext.ForSystem(_options, "tests: quitar el WhatsApp del centro A"))
        {
            system.OrganizationWhatsAppSettings.RemoveRange(system.OrganizationWhatsAppSettings.Where(s => s.OrganizationId == OrgA));
            system.SaveChanges();
        }

        using var context = ContextFor(OrgA);
        var result = await CreateSender(context).SendAsync(OrgA, Mensaje);

        result.Success.Should().BeFalse();
        _handler.Calls.Should().BeEmpty();
    }

    [Theory]
    [InlineData(WhatsAppProviders.Waha)]
    [InlineData(WhatsAppProviders.None)]
    public async Task Centre_with_another_provider_fails_without_calling(string provider)
    {
        Update(OrgA, s => s.Provider = provider);
        using var context = ContextFor(OrgA);

        var result = await CreateSender(context).SendAsync(OrgA, Mensaje);

        result.Success.Should().BeFalse();
        _handler.Calls.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Missing_credentials_fail_without_calling(bool clearPhoneNumberId, bool clearToken)
    {
        Update(OrgA, s =>
        {
            if (clearPhoneNumberId) s.MetaPhoneNumberId = null;
            if (clearToken) s.MetaAccessTokenProtected = null;
        });
        using var context = ContextFor(OrgA);

        var result = await CreateSender(context).SendAsync(OrgA, Mensaje);

        result.Success.Should().BeFalse();
        _handler.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Unreadable_token_fails_without_calling_or_throwing()
    {
        Update(OrgA, s => s.MetaAccessTokenProtected = "manipulado-" + Token);
        using var context = ContextFor(OrgA);

        var result = await CreateSender(context).SendAsync(OrgA, Mensaje);

        result.Success.Should().BeFalse();
        result.Error.Should().NotBeNullOrWhiteSpace();
        _handler.Calls.Should().BeEmpty();
        TokenNowhere(result);
    }

    [Fact]
    public async Task Never_uses_another_centres_credentials()
    {
        // El job fija el tenant de la cita (centro A): pedir el envío del centro B no debe leer sus credenciales.
        using var context = ContextFor(OrgA);

        var result = await CreateSender(context).SendAsync(OrgB, Mensaje);

        result.Success.Should().BeFalse();
        _handler.Calls.Should().BeEmpty();
    }
}
