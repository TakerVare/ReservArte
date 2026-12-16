namespace ReservArte.Infrastructure.Options;

/// <summary>
/// Sección "WhatsApp:Waha" de configuración (H-51): servidor WAHA al que se envían los
/// mensajes. La ApiKey vive en User Secrets / Secrets Manager, nunca en el repositorio.
/// </summary>
public class WahaOptions
{
    public const string SectionName = "WhatsApp:Waha";

    /// <summary>URL base del servidor WAHA, sin barra final.</summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>Clave enviada en la cabecera <c>X-Api-Key</c>.</summary>
    public string ApiKey { get; set; } = string.Empty;
}
