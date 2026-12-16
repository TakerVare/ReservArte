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
/// Configuración de WhatsApp del centro (H-51, H-62, H-66). Leer no crea la
/// fila. El token de Meta se guarda cifrado con <see cref="ISecretProtector"/>
/// y nunca se devuelve: la respuesta solo indica si hay uno guardado. Pasar a
/// WAHA exige aceptar el riesgo (el validador) y registra quién y cuándo.
/// </summary>
public class WhatsAppSettingsService : IWhatsAppSettingsService
{
    private readonly AppDbContext _context;
    private readonly ICurrentOrganizationService _currentOrganization;
    private readonly ISecretProtector _secretProtector;
    private readonly ICurrentUserService _currentUser;
    private readonly TimeProvider _timeProvider;

    public WhatsAppSettingsService(
        AppDbContext context,
        ICurrentOrganizationService currentOrganization,
        ISecretProtector secretProtector,
        ICurrentUserService currentUser,
        TimeProvider timeProvider)
    {
        _context = context;
        _currentOrganization = currentOrganization;
        _secretProtector = secretProtector;
        _currentUser = currentUser;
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
            case WhatsAppProviders.Waha:
                settings.WahaSession = request.WahaSession;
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

    private static WhatsAppSettingsDto ToDto(OrganizationWhatsAppSettings? settings) =>
        settings is null
            ? new WhatsAppSettingsDto(WhatsAppProviders.None, null, null, false, null)
            : new WhatsAppSettingsDto(
                settings.Provider,
                settings.WahaSession,
                settings.MetaPhoneNumberId,
                settings.MetaAccessTokenProtected is not null,
                settings.WahaRiskAcceptedAt);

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
