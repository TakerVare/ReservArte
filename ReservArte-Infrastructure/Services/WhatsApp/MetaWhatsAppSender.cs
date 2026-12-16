using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Options;
using ReservArte.Infrastructure.Persistence;

namespace ReservArte.Infrastructure.Services.WhatsApp;

/// <summary>
/// Envía WhatsApp por la Cloud API oficial de Meta (H-51), que solo admite plantillas
/// aprobadas en mensajes que inicia la empresa. Nunca lanza por un fallo de envío: devuelve
/// <c>Success = false</c> con el motivo. El token de acceso nunca aparece en los registros
/// ni en los errores.
/// </summary>
public sealed class MetaWhatsAppSender : IWhatsAppSender
{
    private readonly AppDbContext _context;
    private readonly ISecretProtector _secrets;
    private readonly HttpClient _httpClient;
    private readonly MetaWhatsAppOptions _options;
    private readonly ILogger<MetaWhatsAppSender> _logger;

    public MetaWhatsAppSender(
        AppDbContext context,
        ISecretProtector secrets,
        HttpClient httpClient,
        IOptions<MetaWhatsAppOptions> options,
        ILogger<MetaWhatsAppSender> logger)
    {
        _context = context;
        _secrets = secrets;
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public string Provider => WhatsAppProviders.Meta;

    public async Task<WhatsAppSendResult> SendAsync(
        Guid organizationId,
        WhatsAppMessage message,
        CancellationToken cancellationToken = default)
    {
        // La Cloud API solo envía plantillas aprobadas: sin plantilla no hay envío.
        var templateName = message.TemplateName;
        if (string.IsNullOrWhiteSpace(templateName))
        {
            return new WhatsAppSendResult(false, null, "No hay plantilla de WhatsApp para el envío.");
        }

        // Con el filtro de tenant: el job de recordatorios fija el centro de la cita
        // (ICurrentOrganizationService.SetOrganization) antes de enviar. Sin él, o con otro
        // centro, no se ven las credenciales y el envío falla sin llamar a Meta.
        var settings = await _context.OrganizationWhatsAppSettings
            .Where(s => s.OrganizationId == organizationId && s.Provider == WhatsAppProviders.Meta)
            .FirstOrDefaultAsync(cancellationToken);

        if (settings is null)
        {
            return new WhatsAppSendResult(false, null, "El centro no tiene WhatsApp por Meta configurado.");
        }

        if (string.IsNullOrWhiteSpace(settings.MetaPhoneNumberId)
            || string.IsNullOrWhiteSpace(settings.MetaAccessTokenProtected))
        {
            return new WhatsAppSendResult(false, null, "Faltan las credenciales de WhatsApp de Meta (número o token).");
        }

        string token;
        try
        {
            token = _secrets.Unprotect(settings.MetaAccessTokenProtected);
        }
        catch (CryptographicException)
        {
            // Manipulado o cifrado con otras claves u otro propósito: sin detalles,
            // que no llevan el texto protegido.
            _logger.LogWarning("No se pudo descifrar el token de acceso de Meta del centro.");
            return new WhatsAppSendResult(false, null, "No se pudo descifrar el token de acceso de Meta.");
        }

        try
        {
            var url = $"https://graph.facebook.com/{_options.GraphVersion}/{settings.MetaPhoneNumberId}/messages";
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(
                    MetaPayloads.TemplateBody(message.ToPhoneE164, templateName, message.TemplateParameters),
                    Encoding.UTF8,
                    new MediaTypeHeaderValue("application/json")),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                // El motivo de Meta, o el código si la respuesta no es JSON de Meta.
                // Nunca el cuerpo entero: podría repetir datos del envío.
                var metaError = MetaPayloads.ErrorMessage(body);
                var reason = metaError is not null
                    ? $"Meta: {metaError}"
                    : $"Meta respondió HTTP {(int)response.StatusCode}.";
                _logger.LogWarning("Meta respondió {StatusCode} al enviar un WhatsApp.", (int)response.StatusCode);
                return new WhatsAppSendResult(false, null, reason);
            }

            var messageId = MetaPayloads.MessageId(body);
            if (messageId is null)
            {
                _logger.LogWarning("Meta respondió 2xx sin id de mensaje al enviar un WhatsApp.");
                return new WhatsAppSendResult(false, null, "Meta no devolvió un id de mensaje.");
            }

            return new WhatsAppSendResult(true, messageId, null);
        }
        // Un timeout del HttpClient es un fallo de envío; la cancelación del llamador se relanza.
        catch (Exception ex) when (ex is HttpRequestException
            || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            _logger.LogWarning(ex, "No se pudo contactar con la Graph API de Meta.");
            return new WhatsAppSendResult(false, null, "No se pudo contactar con la Graph API de Meta.");
        }
    }
}
