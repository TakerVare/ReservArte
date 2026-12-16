using Microsoft.EntityFrameworkCore;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Persistence;

namespace ReservArte.Infrastructure.Services.WhatsApp;

/// <summary>
/// Remitente de WhatsApp de los avisos (H-51, `1an3cktg5xp`): el remitente
/// registrado cuyo proveedor es el que el centro ha elegido.
/// </summary>
public interface IWhatsAppSenderResolver
{
    Task<IWhatsAppSender?> ResolveAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Lee la fila de <see cref="OrganizationWhatsAppSettings"/> del centro actual con el
/// filtro de tenant: sin centro resuelto no hay fila, y con centro solo se ve la suya,
/// así que nunca devuelve el remitente de otro centro. Con proveedor <c>none</c> o
/// sin remitente registrado para el proveedor, devuelve <c>null</c>: el aviso queda
/// <c>failed</c> sin enviar.
/// </summary>
public sealed class WhatsAppSenderResolver(AppDbContext context, IEnumerable<IWhatsAppSender> senders)
    : IWhatsAppSenderResolver
{
    public async Task<IWhatsAppSender?> ResolveAsync(CancellationToken cancellationToken = default)
    {
        var settings = await context.OrganizationWhatsAppSettings.AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if (settings is null || settings.Provider == WhatsAppProviders.None)
        {
            return null;
        }

        return senders.FirstOrDefault(s => s.Provider == settings.Provider);
    }
}
