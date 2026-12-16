namespace ReservArte.Application.DTOs.Organizations;

/// <summary>Configuración de WhatsApp del centro (H-51).</summary>
public sealed record WhatsAppSettingsDto(
    string Provider,
    string? WahaSession,
    string? MetaPhoneNumberId,
    bool MetaTokenConfigured,
    DateTime? WahaRiskAcceptedAt);

/// <summary>Cuerpo de edición de la configuración de WhatsApp del centro.</summary>
public sealed record UpdateWhatsAppSettingsRequest(
    string Provider,
    string? WahaSession,
    string? MetaPhoneNumberId,
    string? MetaAccessToken,
    bool AcceptWahaRisk);
