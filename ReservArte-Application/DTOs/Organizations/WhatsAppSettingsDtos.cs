namespace ReservArte.Application.DTOs.Organizations;

/// <summary>
/// Configuración de WhatsApp del centro (H-51, 1an3ckth3vv A2). La sesión de
/// WAHA ya no la elige el centro (es siempre <c>default</c>): solo dice si el
/// operador le ha asignado un servidor.
/// </summary>
public sealed record WhatsAppSettingsDto(
    string Provider,
    bool WahaServerAssigned,
    string? MetaPhoneNumberId,
    bool MetaTokenConfigured,
    DateTime? WahaRiskAcceptedAt);

/// <summary>Cuerpo de edición de la configuración de WhatsApp del centro.</summary>
public sealed record UpdateWhatsAppSettingsRequest(
    string Provider,
    string? MetaPhoneNumberId,
    string? MetaAccessToken,
    bool AcceptWahaRisk);
