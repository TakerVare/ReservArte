using System.Globalization;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Options;
using ReservArte.Infrastructure.Persistence;
using ReservArte.Infrastructure.Services;
using ReservArte.IntegrationTests.Infrastructure;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Envío de los recordatorios por email (`1an3cktfxwn`): un aviso de email al que ya le toca sale
/// con el HTML de <c>ReminderEmailLayout</c>, dos enlaces con tokens distintos guardados como hash, y
/// queda <c>sent</c>; si el envío falla queda <c>failed</c> con el error; un aviso de WhatsApp sin proveedor queda <c>failed</c> sin email (`1an3cktg5xp`); lo
/// ya tratado no se reenvía. Tests de aceptación escritos por Claude (H-69): el implementador no los
/// modifica.
/// </summary>
[Collection(ApiCollection.Name)]
public partial class ReminderEmailSendingTests(ApiFactory factory)
{
    private sealed record Scene(Guid Org, string OrgName, Customer Customer, Appointment Appointment, int EmailId, int WhatsAppId);

    /// <summary>
    /// Centro nuevo con umbral de cancelación de 36 h, plantilla con variables y dos recordatorios de
    /// 1000 h (uno por email y otro por WhatsApp) sobre una cita confirmada dentro de una semana: a
    /// los dos ya les toca.
    /// </summary>
    private async Task<Scene> SceneAsync()
    {
        var org = await factory.CreateOrganizationAsync();
        var scene = await factory.CreateAppointmentSceneAsync(org);
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7);
        var appointment = await factory.CreateAppointmentAsync(
            org, scene.Employee, scene.Customer, day, new TimeOnly(10, 30), new TimeOnly(11, 15), AppointmentStatuses.Confirmed);

        await using var scope = factory.CreateTenantScope(org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.OrganizationSettings.Add(new OrganizationSettings
        {
            OrganizationId = org,
            TimeZone = "Europe/Madrid",
            CancellationHoursThreshold = 36,
            MaxNoShowsBeforeBlock = 3,
        });
        var template = new MessageTemplate
        {
            OrganizationId = org,
            Name = "Recordatorio",
            Type = MessageTemplateTypes.EmailReminder,
            Subject = "Tu cita en {{organizationName}}",
            Body = "Hola, {{customerName}}.\n\nTe esperamos el {{appointmentDate}} a las {{appointmentTime}} con {{employeeName}}.",
        };
        db.MessageTemplates.Add(template);
        await db.SaveChangesAsync();
        ReminderConfiguration Reminder(int order, string channel) => new()
        {
            OrganizationId = org,
            ReminderOrder = order,
            HoursBeforeAppointment = 1000,
            Channel = channel,
            MessageTemplateId = template.Id,
        };
        var email = Reminder(1, ReminderChannels.Email);
        var whatsapp = Reminder(2, ReminderChannels.WhatsApp);
        db.ReminderConfigurations.AddRange(email, whatsapp);
        await db.SaveChangesAsync();
        var orgName = await db.Organizations.Where(o => o.Id == org).Select(o => o.Name).SingleAsync();

        return new Scene(org, orgName, scene.Customer, appointment, email.Id, whatsapp.Id);
    }

    private async Task<ReminderDueOutcome> ProcessAsync(Scene scene, int configurationId, string channel)
    {
        await using var scope = factory.CreateTenantScope(scene.Org);
        return await scope.ServiceProvider.GetRequiredService<IReminderService>()
            .ProcessDueAsync(scene.Appointment.Id, configurationId, channel);
    }

    private async Task<ReminderLog> LogAsync(Scene scene, int configurationId)
    {
        await using var scope = factory.CreateTenantScope(scene.Org);
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().ReminderLogs.AsNoTracking()
            .SingleAsync(l => l.AppointmentId == scene.Appointment.Id && l.ReminderConfigurationId == configurationId);
    }

    private async Task<ConfirmationToken[]> TokensAsync(Scene scene)
    {
        await using var scope = factory.CreateTenantScope(scene.Org);
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().ConfirmationTokens.AsNoTracking()
            .Where(t => t.AppointmentId == scene.Appointment.Id)
            .ToArrayAsync();
    }

    private EmailMessage[] EmailsTo(Customer customer) =>
        factory.Emails.Sent.Where(m => m.To == customer.Email).ToArray();

    [GeneratedRegex("href=\"([^\"]*/cita/enlace\\?token=([^\"&]+))\"")]
    private static partial Regex LinkPattern();

    [Fact]
    public async Task Un_aviso_de_email_listo_se_envia_y_queda_sent()
    {
        var scene = await SceneAsync();
        var before = DateTime.UtcNow.AddSeconds(-5);

        var outcome = await ProcessAsync(scene, scene.EmailId, ReminderChannels.Email);

        outcome.Value.Should().Be(ReminderDueOutcomes.Sent);
        var log = await LogAsync(scene, scene.EmailId);
        outcome.ReminderLogId.Should().Be(log.Id);
        log.Status.Should().Be(ReminderLogStatuses.Sent);
        log.SentAt.Should().NotBeNull().And.BeOnOrAfter(before);
        log.ErrorMessage.Should().BeNull();

        var email = EmailsTo(scene.Customer).Should().ContainSingle().Subject;
        email.IsHtml.Should().BeTrue();
        email.Subject.Should().Be($"Tu cita en {scene.OrgName}");
        email.Body.Should().StartWith("<!DOCTYPE html>");
        email.Body.Should().Contain($"Hola, {scene.Customer.FirstName}");
        email.Body.Should().Contain(
            $"el {scene.Appointment.AppointmentDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)} a las 10:30");
        email.Body.Should().Contain("con al menos 36 horas de antelación", "la política sale de la configuración del centro");
        email.Body.Should().Contain("Confirmar asistencia").And.Contain("Cancelar cita");
    }

    [Fact]
    public async Task El_email_lleva_los_enlaces_de_confirmar_y_cancelar_con_tokens_distintos_guardados_como_hash()
    {
        var scene = await SceneAsync();
        var frontend = factory.Services.GetRequiredService<IOptions<AppOptions>>().Value.FrontendBaseUrl.TrimEnd('/');
        var before = DateTime.UtcNow;

        await ProcessAsync(scene, scene.EmailId, ReminderChannels.Email);

        var body = EmailsTo(scene.Customer).Single().Body;
        var links = LinkPattern().Matches(body).Select(m => (Url: m.Groups[1].Value, Token: m.Groups[2].Value)).ToArray();
        links.Should().HaveCount(2, "un botón para confirmar y otro para cancelar");
        links[0].Url.Should().StartWith($"{frontend}/cita/enlace?token=");
        links[0].Token.Should().NotBe(links[1].Token);

        var stored = await TokensAsync(scene);
        stored.Should().HaveCount(2);
        stored.Select(t => t.Action).Should().BeEquivalentTo(ConfirmationTokenActions.Confirm, ConfirmationTokenActions.Cancel);
        // El primer botón es «Confirmar asistencia»; el segundo, «Cancelar cita».
        stored.Single(t => t.Action == ConfirmationTokenActions.Confirm).Token
            .Should().Be(ConfirmationTokenFactory.Hash(Uri.UnescapeDataString(links[0].Token)));
        stored.Single(t => t.Action == ConfirmationTokenActions.Cancel).Token
            .Should().Be(ConfirmationTokenFactory.Hash(Uri.UnescapeDataString(links[1].Token)));
        stored.Should().OnlyContain(t => t.UsedAt == null && t.ExpiresAt > before.AddHours(47));
    }

    [Fact]
    public async Task Si_el_envio_falla_el_aviso_queda_failed_con_el_error_recortado_y_sin_relanzar()
    {
        var scene = await SceneAsync();
        factory.Emails.FailFor(scene.Customer.Email, "Buzón lleno. " + new string('x', 600));

        var outcome = await ProcessAsync(scene, scene.EmailId, ReminderChannels.Email);

        outcome.Value.Should().Be(ReminderDueOutcomes.Failed);
        var log = await LogAsync(scene, scene.EmailId);
        log.Status.Should().Be(ReminderLogStatuses.Failed);
        log.SentAt.Should().BeNull();
        log.ErrorMessage.Should().StartWith("Buzón lleno.").And.HaveLength(500);
        EmailsTo(scene.Customer).Should().BeEmpty();
    }

    [Fact]
    public async Task Un_aviso_de_WhatsApp_de_un_centro_sin_proveedor_queda_failed_sin_enviar_email()
    {
        var scene = await SceneAsync();

        var outcome = await ProcessAsync(scene, scene.WhatsAppId, ReminderChannels.WhatsApp);

        outcome.Value.Should().Be(ReminderDueOutcomes.Failed);
        var log = await LogAsync(scene, scene.WhatsAppId);
        log.Status.Should().Be(ReminderLogStatuses.Failed);
        log.SentAt.Should().BeNull();
        log.ErrorMessage.Should().NotBeNullOrWhiteSpace();
        EmailsTo(scene.Customer).Should().BeEmpty();
        (await TokensAsync(scene)).Should().BeEmpty();
    }

    [Fact]
    public async Task Un_aviso_ya_enviado_no_se_reenvia()
    {
        var scene = await SceneAsync();
        await ProcessAsync(scene, scene.EmailId, ReminderChannels.Email);

        var second = await ProcessAsync(scene, scene.EmailId, ReminderChannels.Email);

        second.Value.Should().Be(ReminderDueOutcomes.AlreadyHandled);
        EmailsTo(scene.Customer).Should().ContainSingle();
        (await TokensAsync(scene)).Should().HaveCount(2);
    }

    [Fact]
    public async Task Un_aviso_fallido_no_se_reintenta_solo()
    {
        var scene = await SceneAsync();
        factory.Emails.FailFor(scene.Customer.Email, "Buzón lleno.");
        await ProcessAsync(scene, scene.EmailId, ReminderChannels.Email);

        var second = await ProcessAsync(scene, scene.EmailId, ReminderChannels.Email);

        second.Value.Should().Be(ReminderDueOutcomes.AlreadyHandled);
    }
}
