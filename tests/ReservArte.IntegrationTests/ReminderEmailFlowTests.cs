using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Jobs;
using ReservArte.Infrastructure.Persistence;
using ReservArte.IntegrationTests.Infrastructure;
using ReservArte.Shared.Api;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Flujo entero de los enlaces del recordatorio (`1an3cktfxwt`, H-54): el job envía el aviso
/// vencido, el email lleva los dos enlaces, la clienta abre el de cancelar (GET, que no cambia nada)
/// y lo pulsa (POST, que cancela); repetirlo da 400. Todo por la API pública, sin sesión.
/// </summary>
[Collection(ApiCollection.Name)]
public partial class ReminderEmailFlowTests(ApiFactory factory)
{
    private const string Links = "/api/v1/appointment-links";

    [GeneratedRegex("/cita/enlace\\?token=([^\"&]+)")]
    private static partial Regex TokenPattern();

    [Fact]
    public async Task Flujo_completo_recordatorio_email_y_cancelacion_desde_el_enlace()
    {
        // Cita confirmada dentro de una semana con un recordatorio por email de 1000 h: ya le toca.
        var org = await factory.CreateOrganizationAsync();
        var scene = await factory.CreateAppointmentSceneAsync(org);
        var appointment = await factory.CreateAppointmentAsync(
            org, scene.Employee, scene.Customer, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7),
            new TimeOnly(10, 0), new TimeOnly(10, 45), AppointmentStatuses.Confirmed);
        int configurationId;
        await using (var scope = factory.CreateTenantScope(org))
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var template = new MessageTemplate
            {
                OrganizationId = org,
                Name = "Recordatorio",
                Type = MessageTemplateTypes.EmailReminder,
                Subject = "Tu cita",
                Body = "Hola, {{customerName}}.",
            };
            db.MessageTemplates.Add(template);
            await db.SaveChangesAsync();
            var configuration = new ReminderConfiguration
            {
                OrganizationId = org,
                ReminderOrder = 1,
                HoursBeforeAppointment = 1000,
                Channel = ReminderChannels.Email,
                MessageTemplateId = template.Id,
            };
            db.ReminderConfigurations.Add(configuration);
            await db.SaveChangesAsync();
            configurationId = configuration.Id;
        }

        // 1. El job, como lo lanzaría Hangfire: sin petición ni tenant.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ReminderJob>()
                .RunAsync(org, appointment.Id, configurationId, ReminderChannels.Email);
        }

        await using (var scope = factory.CreateTenantScope(org))
        {
            (await scope.ServiceProvider.GetRequiredService<AppDbContext>().ReminderLogs.AsNoTracking()
                .SingleAsync(l => l.AppointmentId == appointment.Id)).Status.Should().Be(ReminderLogStatuses.Sent);
        }

        // 2. El email lleva dos enlaces; el segundo botón es «Cancelar cita».
        var email = factory.Emails.Sent.Should().ContainSingle(m => m.To == scene.Customer.Email).Subject;
        var tokens = TokenPattern().Matches(email.Body).Select(m => Uri.UnescapeDataString(m.Groups[1].Value)).ToArray();
        tokens.Should().HaveCount(2);
        var cancelToken = Uri.EscapeDataString(tokens[1]);

        // 3. Abrir el enlace no cambia nada.
        var preview = await factory.SendAsync(HttpMethod.Get, $"{Links}/{cancelToken}", org, token: null);
        preview.Status.Should().Be(HttpStatusCode.OK);
        preview.ShouldBeEnvelope(success: true);
        preview.Data.GetProperty("action").GetString().Should().Be(ConfirmationTokenActions.Cancel);

        // 4. Pulsar «Cancelar» cancela como la clienta.
        var cancel = await factory.SendAsync(HttpMethod.Post, $"{Links}/{cancelToken}", org, token: null);
        cancel.Status.Should().Be(HttpStatusCode.OK);
        cancel.ShouldBeEnvelope(success: true);
        await using (var scope = factory.CreateTenantScope(org))
        {
            var stored = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Appointments.AsNoTracking()
                .SingleAsync(a => a.Id == appointment.Id);
            stored.Status.Should().Be(AppointmentStatuses.CancelledByCustomer);
            stored.CancelledByType.Should().Be(AppointmentCancelledByTypes.Customer);
        }

        // 5. El enlace ya no vale, y el de confirmar tampoco: la cita ya no está confirmada.
        var again = await factory.SendAsync(HttpMethod.Post, $"{Links}/{cancelToken}", org, token: null);
        again.Status.Should().Be(HttpStatusCode.BadRequest);
        again.ShouldBeEnvelope(success: false);
        again.ErrorCode.Should().Be(ErrorCodes.AptLinkInvalid);
        var confirm = await factory.SendAsync(
            HttpMethod.Post, $"{Links}/{Uri.EscapeDataString(tokens[0])}", org, token: null);
        confirm.ErrorCode.Should().Be(ErrorCodes.AptLinkInvalid);
    }
}
