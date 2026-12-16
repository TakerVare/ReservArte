using Microsoft.Extensions.Options;
using ReservArte.Infrastructure.Options;

namespace ReservArte.Infrastructure.Services.WhatsApp;

/// <summary>Servidor WAHA de un centro: URL base y clave de la cabecera <c>X-Api-Key</c>.</summary>
public sealed record WahaServer(string BaseUrl, string ApiKey);

/// <summary>
/// Localiza el servidor WAHA de cada centro (1an3ckth3vv, A2): lo asigna el
/// operador de la plataforma en <c>WhatsApp:Waha:Servers:{organizationId}</c>,
/// nunca el centro.
/// </summary>
public interface IWahaServerResolver
{
    /// <summary>
    /// Servidor del centro, o <c>null</c> si no tiene entrada o la URL o la clave
    /// están vacías: en esos casos no se llama a nada.
    /// </summary>
    WahaServer? For(Guid organizationId);
}

/// <summary>
/// Implementación sobre <see cref="WahaOptions"/>: las claves del diccionario se
/// comparan como <see cref="Guid"/>, así que valen mayúsculas o minúsculas.
/// </summary>
public class WahaServerResolver(IOptions<WahaOptions> options) : IWahaServerResolver
{
    public WahaServer? For(Guid organizationId)
    {
        foreach (var (key, server) in options.Value.Servers)
        {
            if (Guid.TryParse(key, out var id) && id == organizationId)
            {
                if (string.IsNullOrWhiteSpace(server.BaseUrl) || string.IsNullOrWhiteSpace(server.ApiKey))
                {
                    return null;
                }

                return new WahaServer(server.BaseUrl, server.ApiKey);
            }
        }

        return null;
    }
}
