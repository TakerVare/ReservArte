using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReservArte.Application.Common;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Options;
using ReservArte.Infrastructure.Persistence;
using ReservArte.Shared.Api;

namespace ReservArte.Infrastructure.Services.WhatsApp;

/// <summary>
/// Gestiona la sesión de WAHA del centro (H-51): la arranca, lee su estado
/// normalizado y el QR de vinculación. Primero lee la configuración con el
/// filtro de tenant: sin fila, con otro proveedor o sin sesión —incluido un
/// centro que dejó WAHA y conserva la sesión— falla con
/// <c>ORG_WHATSAPP_NOT_WAHA</c> sin llamar al servidor. WAHA caído o con
/// cualquier respuesta no 2xx responde <c>ORG_WHATSAPP_UNAVAILABLE</c>, salvo
/// el 404 del estado, que es <c>not_configured</c>.
/// </summary>
public class WahaSessionService : IWahaSessionService
{
    private const string Starting = "starting";
    private const string Connected = "connected";
    private const string WaitingQr = "waiting_qr";
    private const string Disconnected = "disconnected";
    private const string NotConfigured = "not_configured";

    private readonly HttpClient _httpClient;
    private readonly AppDbContext _context;
    private readonly WahaOptions _options;
    private readonly ILogger<WahaSessionService> _logger;

    public WahaSessionService(
        HttpClient httpClient,
        AppDbContext context,
        IOptions<WahaOptions> options,
        ILogger<WahaSessionService> logger)
    {
        _httpClient = httpClient;
        _context = context;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<Result<WahaSessionStatusDto>> StartAsync(CancellationToken cancellationToken = default)
    {
        var session = await GetSessionAsync(cancellationToken);
        if (session is null)
        {
            return NotWaha<WahaSessionStatusDto>();
        }

        if (string.IsNullOrWhiteSpace(_options.BaseUrl))
        {
            return Unavailable<WahaSessionStatusDto>();
        }

        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Post, _options.BaseUrl.TrimEnd('/') + "/api/sessions/start")
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(new { name = session }),
                    Encoding.UTF8,
                    new MediaTypeHeaderValue("application/json")),
            };
            request.Headers.Add("X-Api-Key", _options.ApiKey);

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogWahaFailure(response);
                return Unavailable<WahaSessionStatusDto>();
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return Result<WahaSessionStatusDto>.Ok(new WahaSessionStatusDto(Normalize(ReadStatus(body))));
        }
        catch (Exception ex) when (NetworkFailure(ex, cancellationToken))
        {
            _logger.LogWarning(ex, "No se pudo contactar con WAHA.");
            return Unavailable<WahaSessionStatusDto>();
        }
    }

    public async Task<Result<WahaSessionStatusDto>> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        var session = await GetSessionAsync(cancellationToken);
        if (session is null)
        {
            return NotWaha<WahaSessionStatusDto>();
        }

        if (string.IsNullOrWhiteSpace(_options.BaseUrl))
        {
            return Unavailable<WahaSessionStatusDto>();
        }

        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get, _options.BaseUrl.TrimEnd('/') + $"/api/sessions/{session}");
            request.Headers.Add("X-Api-Key", _options.ApiKey);

            using var response = await _httpClient.SendAsync(request, cancellationToken);

            // El servidor no conoce la sesión (se borró o nunca se creó):
            // no es un fallo, la configuración del centro sigue siendo válida.
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return Result<WahaSessionStatusDto>.Ok(new WahaSessionStatusDto(NotConfigured));
            }

            if (!response.IsSuccessStatusCode)
            {
                LogWahaFailure(response);
                return Unavailable<WahaSessionStatusDto>();
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return Result<WahaSessionStatusDto>.Ok(new WahaSessionStatusDto(Normalize(ReadStatus(body))));
        }
        catch (Exception ex) when (NetworkFailure(ex, cancellationToken))
        {
            _logger.LogWarning(ex, "No se pudo contactar con WAHA.");
            return Unavailable<WahaSessionStatusDto>();
        }
    }

    public async Task<Result<WahaQrDto>> GetQrAsync(CancellationToken cancellationToken = default)
    {
        var session = await GetSessionAsync(cancellationToken);
        if (session is null)
        {
            return NotWaha<WahaQrDto>();
        }

        if (string.IsNullOrWhiteSpace(_options.BaseUrl))
        {
            return Unavailable<WahaQrDto>();
        }

        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get, _options.BaseUrl.TrimEnd('/') + $"/api/{session}/auth/qr?format=image");
            request.Headers.Add("X-Api-Key", _options.ApiKey);

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogWahaFailure(response);
                return Unavailable<WahaQrDto>();
            }

            var png = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            return Result<WahaQrDto>.Ok(new WahaQrDto(Convert.ToBase64String(png)));
        }
        catch (Exception ex) when (NetworkFailure(ex, cancellationToken))
        {
            _logger.LogWarning(ex, "No se pudo contactar con WAHA.");
            return Unavailable<WahaQrDto>();
        }
    }

    /// <summary>
    /// La sesión de WAHA del centro de la petición, con el filtro de tenant:
    /// <c>null</c> si el centro no tiene fila, usa otro proveedor o no tiene
    /// sesión. En esos casos no se llama a WAHA.
    /// </summary>
    private async Task<string?> GetSessionAsync(CancellationToken cancellationToken)
    {
        var settings = await _context.OrganizationWhatsAppSettings.AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if (settings is null
            || settings.Provider != WhatsAppProviders.Waha
            || string.IsNullOrWhiteSpace(settings.WahaSession))
        {
            return null;
        }

        return settings.WahaSession;
    }

    /// <summary>
    /// Estado de WAHA → estado normalizado que expone la API (H-51):
    /// WORKING → connected, SCAN_QR_CODE → waiting_qr, STARTING → starting;
    /// el resto (FAILED, STOPPED, desconocido) → disconnected.
    /// </summary>
    private static string Normalize(string? wahaStatus) => wahaStatus switch
    {
        "WORKING" => Connected,
        "SCAN_QR_CODE" => WaitingQr,
        "STARTING" => Starting,
        _ => Disconnected,
    };

    /// <summary>El <c>status</c> del cuerpo JSON de WAHA, o <c>null</c> si falta o no es JSON.</summary>
    private static string? ReadStatus(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("status", out var status)
                && status.ValueKind == JsonValueKind.String
                    ? status.GetString()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Un timeout del HttpClient es un fallo de contacto; la cancelación del
    /// llamador se relanza (patrón del remitente de WAHA).
    /// </summary>
    private static bool NetworkFailure(Exception ex, CancellationToken cancellationToken) =>
        ex is HttpRequestException
        || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested);

    private void LogWahaFailure(HttpResponseMessage response) =>
        _logger.LogWarning("WAHA respondió {StatusCode} al gestionar la sesión.", (int)response.StatusCode);

    private static Result<T> NotWaha<T>() =>
        Result<T>.Fail(
            ErrorCodes.OrgWhatsappNotWaha,
            "El centro no tiene WhatsApp por WAHA configurado.");

    private static Result<T> Unavailable<T>() =>
        Result<T>.Fail(
            ErrorCodes.OrgWhatsappUnavailable,
            "WAHA no está disponible.");
}
