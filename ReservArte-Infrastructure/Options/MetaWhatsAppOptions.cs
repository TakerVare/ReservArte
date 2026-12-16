namespace ReservArte.Infrastructure.Options;

/// <summary>
/// Sección "WhatsApp:Meta" de configuración (H-51): versión de la Graph API de Meta
/// a la que se envían los mensajes por la Cloud API.
/// </summary>
public class MetaWhatsAppOptions
{
    public const string SectionName = "WhatsApp:Meta";

    /// <summary>Versión de la Graph API de Meta (p. ej. "v21.0").</summary>
    public string GraphVersion { get; set; } = "v21.0";
}
