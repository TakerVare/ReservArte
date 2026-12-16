using Microsoft.EntityFrameworkCore;
using ReservArte.Application.Common;
using ReservArte.Application.DTOs.Organizations;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Domain.Interfaces;
using ReservArte.Infrastructure.Persistence;
using ReservArte.Shared.Api;

namespace ReservArte.Infrastructure.Services.WhatsApp;

/// <summary>
/// Configuración de WhatsApp del centro (H-51, H-62, H-66, 1an3ckth3vv A2).
/// Leer no crea la fila. El token de Meta se guarda cifrado con
/// <see cref="ISecretProtector"/> y nunca se devuelve: la respuesta solo
/// indica si hay uno guardado. Pasar a WAHA exige aceptar el riesgo (el
/// validador) y que el operador haya asignado al centro un servidor (409
/// <c>ORG_WHATSAPP_NO_WAHA_SERVER</c> si no); registra quién y cuándo. La
/// sesión de WAHA ya no la elige el centro (es siempre <c>default</c>): al
/// guardar, la columna queda vacía.
/// </summary>
public class WhatsAppSettingsService : IWhatsAppSettingsService
{
    private readonly AppDbContext _context;
    private readonly ICurrentOrganizationService _currentOrganization;
    private readonly ISecretProtector _secretProtector;
    private readonly ICurrentUserService _currentUser;
    private readonly IWahaServerResolver _serverResolver;
    private readonly TimeProvider _timeProvider;

    public WhatsAppSettingsService(
        AppDbContext context,
        ICurrentOrganizationService currentOrganization,
        ISecretProtector secretProtector,
        ICurrentUserService currentUser,
        IWahaServerResolver serverResolver,
        TimeProvider timeProvider)
    {
        _context = context;
        _currentOrganization = currentOrganization;
        _secretProtector = secretProtector;
        _currentUser = currentUser;
        _serverResolver = serverResolver;
        _timeProvider = timeProvider;
    }

    public async Task<Result<WhatsAppSettingsDto>> GetAsync(CancellationToken cancellationToken = default)
    {
        if (!_currentOrganization.IsResolved)
        {
            return TenantNotResolved();
        }

        // Leer no crea la fila: un centro sin fila no tiene WhatsApp.
        var settings = await _context.OrganizationWhatsAppSettings.AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        return Result<WhatsAppSettingsDto>.Ok(ToDto(settings));
    }

    public async Task<Result<WhatsAppSettingsDto>> UpdateAsync(
        UpdateWhatsAppSettingsRequest request, CancellationToken cancellationToken = default)
    {
        if (!_currentOrganization.IsResolved)
        {
            return TenantNotResolved();
        }

        var settings = await _context.OrganizationWhatsAppSettings.FirstOrDefaultAsync(cancellationToken);

        // Pasar a WAHA exige que el operador haya asignado al centro un
        // servidor (1an3ckth3vv, A2); sin él, no se guarda nada.
        if (request.Provider == WhatsAppProviders.Waha &&
            _serverResolver.For(_currentOrganization.OrganizationId!.Value) is null)
        {
            return NoWahaServer();
        }

        // Sin token guardado, no se puede pasar a Meta con token vacío o
        // nulo: se exige el primero. Si hay uno guardado, el vacío lo conserva.
        if (request.Provider == WhatsAppProviders.Meta &&
            string.IsNullOrWhiteSpace(request.MetaAccessToken) &&
            settings?.MetaAccessTokenProtected is null)
        {
            return TokenRequired();
        }

        var isNew = settings is null;
        settings ??= new OrganizationWhatsAppSettings();

        var now = _timeProvider.GetUtcNow().UtcDateTime;

        // El validador ya ha exigido un proveedor del catálogo y, según el
        // proveedor, los datos que necesita.
        settings.Provider = request.Provider!;

        switch (request.Provider)
        {
            case WhatsAppProviders.Meta:
                settings.MetaPhoneNumberId = request.MetaPhoneNumberId;
                if (!string.IsNullOrWhiteSpace(request.MetaAccessToken))
                {
                    settings.MetaAccessTokenProtected = _secretProtector.Protect(request.MetaAccessToken!);
                }

                break;

            // El validador exige la aceptación en cada PUT con proveedor waha,
            // así que cada guardado registra quién aceptó el aviso y cuándo.
            // La sesión ya no se guarda (1an3ckth3vv, A2): es siempre
            // `default`; la columna se retira en la migración correspondiente.
            case WhatsAppProviders.Waha:
                settings.WahaSession = null;
                settings.WahaRiskAcceptedAt = now;
                settings.WahaRiskAcceptedByUserId = _currentUser.UserId;
                break;
        }

        if (isNew)
        {
            // El tenant se impone aquí: una petición no puede crear la
            // configuración de otro centro.
            settings.OrganizationId = _currentOrganization.OrganizationId!.Value;
            _context.OrganizationWhatsAppSettings.Add(settings);
        }
        else
        {
            settings.UpdatedAt = now;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return Result<WhatsAppSettingsDto>.Ok(ToDto(settings));
    }

    /// <summary>
    /// La lectura dice si el operador le ha asignado un servidor de WAHA
    /// (1an3ckth3vv, A2), con o sin fila de configuración.
    /// </summary>
    private WhatsAppSettingsDto ToDto(OrganizationWhatsAppSettings? settings)
    {
        var wahaServerAssigned =
            _serverResolver.For(_currentOrganization.OrganizationId!.Value) is not null;

        return settings is null
            ? new WhatsAppSettingsDto(WhatsAppProviders.None, wahaServerAssigned, null, false, null)
            : new WhatsAppSettingsDto(
                settings.Provider,
                wahaServerAssigned,
                settings.MetaPhoneNumberId,
                settings.MetaAccessTokenProtected is not null,
                settings.WahaRiskAcceptedAt);
    }

    private static Result<WhatsAppSettingsDto> NoWahaServer() =>
        Result<WhatsAppSettingsDto>.Fail(
            ErrorCodes.OrgWhatsappNoWahaServer,
            "Al centro no se le ha asignado un servidor de WAHA.");

    private static Result<WhatsAppSettingsDto> TokenRequired() =>
        Result<WhatsAppSettingsDto>.Fail(
            ErrorCodes.GenValidationFailed,
            "El token de acceso de Meta es obligatorio.",
            new[]
            {
                new ApiErrorDetail
                {
                    Field = "metaAccessToken",
                    Code = "MetaAccessTokenRequired",
                    Message = "El token de acceso de Meta es obligatorio.",
                },
            });

    private static Result<WhatsAppSettingsDto> TenantNotResolved() =>
        Result<WhatsAppSettingsDto>.Fail(
            ErrorCodes.OrgTenantNotResolved,
            "No se ha podido resolver la organización de la petición.");
}
