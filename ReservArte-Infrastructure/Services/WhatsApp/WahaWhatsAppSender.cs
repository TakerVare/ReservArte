using System.Net.Http.Headers;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Options;
using ReservArte.Infrastructure.Persistence;

namespace ReservArte.Infrastructure.Services.WhatsApp;

/// <summary>
/// Envía WhatsApp a través de WAHA (H-51, 1an3ckth3vv A2) por el servidor que el
/// operador de la plataforma asigna al centro, siempre con la sesión
/// <see cref="WahaOptions.DefaultSession"/>: la guardada en la fila no se usa.
/// Nunca lanza por un fallo de envío: devuelve <c>Success = false</c> con el
/// motivo. No registra el texto del mensaje.
/// </summary>
public class WahaWhatsAppSender : IWhatsAppSender
{
    private readonly HttpClient _httpClient;
    private readonly AppDbContext _context;
    private readonly IWahaServerResolver _serverResolver;
    private readonly ILogger<WahaWhatsAppSender> _logger;

    public WahaWhatsAppSender(
        HttpClient httpClient,
        AppDbContext context,
        IWahaServerResolver serverResolver,
        ILogger<WahaWhatsAppSender> logger)
    {
        _httpClient = httpClient;
        _context = context;
        _serverResolver = serverResolver;
        _logger = logger;
    }

    public string Provider => WhatsAppProviders.Waha;

    public async Task<WhatsAppSendResult> SendAsync(
        Guid organizationId,
        WhatsAppMessage message,
        CancellationToken cancellationToken = default)
    {
        // Con el filtro de tenant: el job de recordatorios fija el centro de la cita
        // (ICurrentOrganizationService.SetOrganization) antes de enviar. Sin él, o con otro
        // centro, no se ve ninguna fila y el envío falla sin llamar a WAHA.
        var usesWaha = await _context.OrganizationWhatsAppSettings
            .Where(s => s.OrganizationId == organizationId && s.Provider == WhatsAppProviders.Waha)
            .AnyAsync(cancellationToken);

        if (!usesWaha)
        {
            return new WhatsAppSendResult(false, null, "El centro no usa WhatsApp por WAHA.");
        }

        // El servidor lo asigna el operador (1an3ckth3vv, A2); sin él, no se envía.
        var server = _serverResolver.For(organizationId);
        if (server is null)
        {
            return new WhatsAppSendResult(false, null, "El centro no tiene un servidor de WAHA asignado.");
        }

        try
        {
            var url = server.BaseUrl.TrimEnd('/') + "/api/sendText";
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(
                    WahaPayloads.SendTextBody(WahaOptions.DefaultSession, message.ToPhoneE164, message.Text),
                    Encoding.UTF8,
                    new MediaTypeHeaderValue("application/json")),
            };
            request.Headers.Add("X-Api-Key", server.ApiKey);

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("WAHA respondió {StatusCode} al enviar un WhatsApp.", (int)response.StatusCode);
                return new WhatsAppSendResult(false, null, $"WAHA respondió {(int)response.StatusCode}.");
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return new WhatsAppSendResult(true, WahaPayloads.MessageId(body), null);
        }
        // Un timeout del HttpClient es un fallo de envío; la cancelación del llamador se relanza.
        catch (Exception ex) when (ex is HttpRequestException
            || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            _logger.LogWarning(ex, "No se pudo contactar con WAHA.");
            return new WhatsAppSendResult(false, null, "No se pudo contactar con WAHA.");
        }
    }
}
