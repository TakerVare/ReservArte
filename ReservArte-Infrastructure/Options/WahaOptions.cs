namespace ReservArte.Infrastructure.Options;

/// <summary>
/// Sección "WhatsApp:Waha" de configuración (H-51, 1an3ckth3vv A2): un servidor
/// WAHA Core por centro, asignado por el operador de la plataforma en
/// <c>Servers:{organizationId}</c> (URL y clave); nunca lo elige el centro. La
/// sesión es siempre <see cref="DefaultSession"/>: WAHA Core no admite varias.
/// Las claves viven en User Secrets / Secrets Manager, nunca en el repositorio.
/// </summary>
public class WahaOptions
{
    public const string SectionName = "WhatsApp:Waha";

    /// <summary>Única sesión que admite WAHA Core (varias sesiones requieren WAHA Plus).</summary>
    public const string DefaultSession = "default";

    /// <summary>Servidor de cada centro; la clave es el id de la organización.</summary>
    public Dictionary<string, WahaServerOptions> Servers { get; set; } = [];
}

/// <summary>Servidor WAHA de un centro: URL base y clave de la cabecera <c>X-Api-Key</c>.</summary>
public class WahaServerOptions
{
    /// <summary>URL base del servidor, sin barra final.</summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>Clave enviada en la cabecera <c>X-Api-Key</c>.</summary>
    public string ApiKey { get; set; } = string.Empty;
}
