using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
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
/// Comprueba la conexión con Meta del número y el token guardados por el centro
/// (H-51, H-62): <c>GET</c> a la Graph API con el token descifrado. Primero lee
/// la configuración con el filtro de tenant: sin fila, con otro proveedor —
/// incluido un centro que pasó a WAHA y conserva los datos de Meta— o sin
/// credenciales devuelve <c>not_configured</c> sin llamar a Meta. Un token que
/// no se puede descifrar, o un 400, 401 o 403 de Meta, devuelve
/// <c>invalid_credentials</c>; cualquier otra respuesta de Meta o un fallo de
/// contacto, <c>ORG_WHATSAPP_UNAVAILABLE</c>. El token nunca aparece en la
/// respuesta ni en los registros.
/// </summary>
public class MetaStatusService : IMetaStatusService
{
    private const string Connected = "connected";
    private const string InvalidCredentials = "invalid_credentials";
    private const string NotConfigured = "not_configured";

    private readonly HttpClient _httpClient;
    private readonly AppDbContext _context;
    private readonly ISecretProtector _secrets;
    private readonly MetaWhatsAppOptions _options;
    private readonly ILogger<MetaStatusService> _logger;

    public MetaStatusService(
        HttpClient httpClient,
        AppDbContext context,
        ISecretProtector secrets,
        IOptions<MetaWhatsAppOptions> options,
        ILogger<MetaStatusService> logger)
    {
        _httpClient = httpClient;
        _context = context;
        _secrets = secrets;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<Result<MetaStatusDto>> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        // Con el filtro de tenant: sin fila de este centro, o si no usa Meta,
        // no hay nada que comprobar (y los datos de Meta conservados tras pasar
        // a WAHA no valen).
        var settings = await _context.OrganizationWhatsAppSettings.AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if (settings is null
            || settings.Provider != WhatsAppProviders.Meta
            || string.IsNullOrWhiteSpace(settings.MetaPhoneNumberId)
            || string.IsNullOrWhiteSpace(settings.MetaAccessTokenProtected))
        {
            return Result<MetaStatusDto>.Ok(new MetaStatusDto(NotConfigured, null));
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
            return Result<MetaStatusDto>.Ok(new MetaStatusDto(InvalidCredentials, null));
        }

        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"https://graph.facebook.com/{_options.GraphVersion}/{settings.MetaPhoneNumberId}?fields=display_phone_number,verified_name");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var response = await _httpClient.SendAsync(request, cancellationToken);

            // Meta rechazó el token o el número: la configuración del centro es inválida.
            if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                _logger.LogWarning("Meta respondió {StatusCode} al comprobar la conexión.", (int)response.StatusCode);
                return Result<MetaStatusDto>.Ok(new MetaStatusDto(InvalidCredentials, null));
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Meta respondió {StatusCode} al comprobar la conexión.", (int)response.StatusCode);
                return Unavailable();
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return Result<MetaStatusDto>.Ok(new MetaStatusDto(Connected, ReadDisplayPhoneNumber(body)));
        }
        // Un timeout del HttpClient es un fallo de contacto; la cancelación del
        // llamador se relanza (patrón del remitente de WAHA).
        catch (Exception ex) when (NetworkFailure(ex, cancellationToken))
        {
            _logger.LogWarning(ex, "No se pudo contactar con la Graph API de Meta.");
            return Unavailable();
        }
    }

    /// <summary>El <c>display_phone_number</c> de la respuesta de la Graph API, o <c>null</c> si falta o no es JSON.</summary>
    private static string? ReadDisplayPhoneNumber(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("display_phone_number", out var display)
                && display.ValueKind == JsonValueKind.String
                    ? display.GetString()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Un timeout del HttpClient es un fallo de contacto; la cancelación del
    /// llamador se relanza.
    /// </summary>
    private static bool NetworkFailure(Exception ex, CancellationToken cancellationToken) =>
        ex is HttpRequestException
        || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested);

    private static Result<MetaStatusDto> Unavailable() =>
        Result<MetaStatusDto>.Fail(
            ErrorCodes.OrgWhatsappUnavailable,
            "Meta no está disponible.");
}
