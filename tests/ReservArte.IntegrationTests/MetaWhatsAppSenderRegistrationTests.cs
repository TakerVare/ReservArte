using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using ReservArte.Application.Interfaces;
using ReservArte.Infrastructure.Services.WhatsApp;
using ReservArte.IntegrationTests.Infrastructure;
using Xunit;

namespace ReservArte.IntegrationTests;

/// <summary>
/// El envío por Meta está registrado en la API (`1an3cktg5xm`): entre los <see cref="IWhatsAppSender"/>
/// hay uno con proveedor <c>meta</c>, que es <see cref="MetaWhatsAppSender"/> y se resuelve con sus
/// dependencias. Sin activar nada en los recordatorios. Test de aceptación escrito por Claude (H-69):
/// el implementador no lo modifica.
/// </summary>
[Collection(ApiCollection.Name)]
public class MetaWhatsAppSenderRegistrationTests(ApiFactory factory)
{
    [Fact]
    public void Api_resolves_the_meta_sender_among_the_whatsapp_senders()
    {
        using var scope = factory.Services.CreateScope();

        var senders = scope.ServiceProvider.GetServices<IWhatsAppSender>().ToList();

        senders.Should().ContainSingle(s => s.Provider == "meta")
            .Which.Should().BeOfType<MetaWhatsAppSender>();
    }
}
