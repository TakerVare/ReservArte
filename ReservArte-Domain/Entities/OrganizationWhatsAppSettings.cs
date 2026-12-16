namespace ReservArte.Domain.Entities;

/// <summary>
/// WhatsApp de un centro (H-51): qué proveedor usa y con qué credenciales. Una
/// fila por organización; un centro sin fila no tiene WhatsApp (proveedor
/// <see cref="WhatsAppProviders.None"/>).
/// </summary>
public class OrganizationWhatsAppSettings
{
    public const int WahaSessionMaxLength = 100;
    public const int MetaPhoneNumberIdMaxLength = 50;

    /// <summary>El token cifrado ocupa más que el original.</summary>
    public const int MetaAccessTokenProtectedMaxLength = 2000;

    public int Id { get; set; }

    public Guid OrganizationId { get; set; }

    /// <summary>Valores de <see cref="WhatsAppProviders"/>.</summary>
    public string Provider { get; set; } = WhatsAppProviders.None;

    /// <summary>Sesión de WAHA del centro. Solo con proveedor <c>waha</c>.</summary>
    public string? WahaSession { get; set; }

    /// <summary>Identificador del número en Meta Cloud API. Solo con proveedor <c>meta</c>.</summary>
    public string? MetaPhoneNumberId { get; set; }

    /// <summary>Token de acceso de Meta, cifrado: nunca en claro en la base.</summary>
    public string? MetaAccessTokenProtected { get; set; }

    /// <summary>Cuándo se aceptó el aviso de riesgo de WAHA (H-66).</summary>
    public DateTime? WahaRiskAcceptedAt { get; set; }

    /// <summary>Quién lo aceptó (H-66): el Id del usuario, que es el del empleado.</summary>
    public int? WahaRiskAcceptedByUserId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public Organization Organization { get; set; } = null!;
}

/// <summary>Valores admitidos por <see cref="OrganizationWhatsAppSettings.Provider"/>.</summary>
public static class WhatsAppProviders
{
    public const string None = "none";
    public const string Waha = "waha";
    public const string Meta = "meta";

    public static readonly IReadOnlyCollection<string> All = new[] { None, Waha, Meta };
}
