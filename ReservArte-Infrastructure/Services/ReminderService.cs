using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Domain.Interfaces;
using ReservArte.Infrastructure.Options;
using ReservArte.Infrastructure.Services.WhatsApp;

namespace ReservArte.Infrastructure.Services;

/// <summary>
/// Programación de los recordatorios de cita (RA-869d7f5zq).
///
/// Cada aviso es un <see cref="ReminderLog"/> que nace <c>pending</c> al
/// programarse, uno por cita, recordatorio y canal (H-49), más un job en la cola
/// para su hora. El job no confía en lo que se sabía al programarlo: cuando le
/// llega la hora vuelve a mirar la cita. Por eso mover una cita solo exige
/// programar de nuevo: el job antiguo se descarta solo si la cita se fue a más
/// tarde, y si se adelantó, el nuevo llega antes y el antiguo encuentra el aviso
/// ya tratado.
/// </summary>
public class ReminderService : IReminderService
{
    /// <summary>
    /// Margen al comparar la hora prevista con el reloj: la cola dispara con
    /// algunos segundos de diferencia.
    /// </summary>
    private static readonly TimeSpan DueTolerance = TimeSpan.FromMinutes(1);

    private readonly IReminderRepository _reminders;
    private readonly IAppointmentRepository _appointments;
    private readonly IReminderJobScheduler _jobs;
    private readonly IBusinessClock _businessClock;
    private readonly ICurrentOrganizationService _currentOrganization;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ReminderService> _logger;
    private readonly IEmailService _email;
    private readonly IOrganizationRepository _organizations;
    private readonly IOrganizationSettingsRepository _settings;
    private readonly IOptions<AppOptions> _app;
    private readonly IWhatsAppSenderResolver _whatsApp;

    public ReminderService(
        IReminderRepository reminders,
        IAppointmentRepository appointments,
        IReminderJobScheduler jobs,
        IBusinessClock businessClock,
        ICurrentOrganizationService currentOrganization,
        TimeProvider timeProvider,
        ILogger<ReminderService> logger,
        IEmailService email,
        IOrganizationRepository organizations,
        IOrganizationSettingsRepository settings,
        IOptions<AppOptions> app,
        IWhatsAppSenderResolver whatsApp)
    {
        _reminders = reminders;
        _appointments = appointments;
        _jobs = jobs;
        _businessClock = businessClock;
        _currentOrganization = currentOrganization;
        _timeProvider = timeProvider;
        _logger = logger;
        _email = email;
        _organizations = organizations;
        _settings = settings;
        _app = app;
        _whatsApp = whatsApp;
    }

    public async Task ScheduleForAppointmentAsync(int appointmentId, CancellationToken cancellationToken = default)
    {
        try
        {
            await ScheduleAsync(appointmentId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // La cita ya está confirmada y guardada: quedarse sin aviso es peor
            // que devolver un error por algo que la persona no puede arreglar.
            _logger.LogError(ex, "No se pudieron programar los recordatorios de la cita {AppointmentId}", appointmentId);
        }
    }

    private async Task ScheduleAsync(int appointmentId, CancellationToken cancellationToken)
    {
        if (_currentOrganization.OrganizationId is not { } organizationId)
        {
            return;
        }

        var appointment = await _appointments.GetByIdAsync(appointmentId, cancellationToken);
        if (appointment is not { IsActive: true, Status: AppointmentStatuses.Confirmed })
        {
            return;
        }

        var configurations = await _reminders.GetActiveConfigurationsAsync(cancellationToken);
        if (configurations.Count == 0)
        {
            return;
        }

        var timeZone = await _businessClock.FindTimeZoneAsync(cancellationToken) ?? TimeZoneInfo.Utc;
        var now = _timeProvider.GetUtcNow();
        var logs = await _reminders.GetLogsForAppointmentAsync(appointmentId, cancellationToken);
        var scheduled = new List<(ReminderJobKey Key, DateTimeOffset SendAt)>();

        foreach (var configuration in configurations)
        {
            var sendAtUtc = ReminderSchedule.SendAtUtc(
                appointment.AppointmentDate, appointment.StartTime, configuration, timeZone);

            // Sin hora válida o con la hora ya pasada (cita confirmada con poca
            // antelación), ese aviso no se manda.
            if (sendAtUtc is not { } sendAt || sendAt <= now.UtcDateTime)
            {
                continue;
            }

            foreach (var channel in ChannelsOf(configuration))
            {
                var log = logs.FirstOrDefault(
                    l => l.ReminderConfigurationId == configuration.Id && l.Channel == channel);

                // Enviado o fallido: no se repite aunque la cita se mueva.
                if (log is not null && log.Status != ReminderLogStatuses.Pending)
                {
                    continue;
                }

                if (log is null)
                {
                    _reminders.AddLog(new ReminderLog
                    {
                        AppointmentId = appointment.Id,
                        ReminderConfigurationId = configuration.Id,
                        Channel = channel,
                    });
                }

                scheduled.Add((
                    new ReminderJobKey(organizationId, appointment.Id, configuration.Id, channel),
                    new DateTimeOffset(sendAt, TimeSpan.Zero)));
            }
        }

        // Primero los registros y después la cola: un job sin registro lo
        // crearía al llegar su hora, pero un registro que no se guarda dejaría
        // el aviso sin rastro.
        await _reminders.SaveChangesAsync(cancellationToken);

        foreach (var (key, sendAt) in scheduled)
        {
            _jobs.Schedule(key, sendAt);
        }

        _logger.LogInformation(
            "Cita {AppointmentId}: {Count} recordatorio(s) programado(s)", appointment.Id, scheduled.Count);
    }

    public async Task<ReminderDueOutcome> ProcessDueAsync(
        int appointmentId, int reminderConfigurationId, string channel, CancellationToken cancellationToken = default)
    {
        var appointment = await _appointments.GetByIdAsync(appointmentId, cancellationToken);
        var configuration = await _reminders.GetConfigurationAsync(reminderConfigurationId, cancellationToken);
        var log = await _reminders.GetLogAsync(appointmentId, reminderConfigurationId, channel, cancellationToken);

        if (log is not null && log.Status != ReminderLogStatuses.Pending)
        {
            return new ReminderDueOutcome(ReminderDueOutcomes.AlreadyHandled, log.Id);
        }

        // Cita cancelada, cerrada, retirada o de otro centro; recordatorio
        // desactivado o que ya no usa este canal: el aviso pendiente sobra.
        if (appointment is not { IsActive: true, Status: AppointmentStatuses.Confirmed }
            || configuration is not { IsActive: true }
            || !ChannelsOf(configuration).Contains(channel))
        {
            if (log is not null)
            {
                _reminders.RemoveLog(log);
                await _reminders.SaveChangesAsync(cancellationToken);
            }

            return new ReminderDueOutcome(ReminderDueOutcomes.Discarded);
        }

        var timeZone = await _businessClock.FindTimeZoneAsync(cancellationToken) ?? TimeZoneInfo.Utc;
        var sendAtUtc = ReminderSchedule.SendAtUtc(
            appointment.AppointmentDate, appointment.StartTime, configuration, timeZone);

        // La cita se movió a más tarde después de programar este job: hay otro
        // en la cola para la hora nueva.
        if (sendAtUtc is { } sendAt && sendAt - DueTolerance > _timeProvider.GetUtcNow().UtcDateTime)
        {
            return new ReminderDueOutcome(ReminderDueOutcomes.NotYet, log?.Id);
        }

        if (log is null)
        {
            log = new ReminderLog
            {
                AppointmentId = appointmentId,
                ReminderConfigurationId = reminderConfigurationId,
                Channel = channel,
            };
            _reminders.AddLog(log);
            await _reminders.SaveChangesAsync(cancellationToken);
        }

        // Cada canal se envía ya (H-51): el email con su layout y el WhatsApp por
        // el proveedor que el centro ha elegido.
        if (channel == ReminderChannels.Email)
        {
            return await SendEmailAsync(appointmentId, configuration, log, cancellationToken);
        }

        if (channel == ReminderChannels.WhatsApp)
        {
            return await SendWhatsAppAsync(appointmentId, configuration, log, cancellationToken);
        }

        _logger.LogInformation(
            "Recordatorio {ReminderLogId} de la cita {AppointmentId} listo para enviar por {Channel}",
            log.Id,
            appointmentId,
            channel);

        return new ReminderDueOutcome(ReminderDueOutcomes.Ready, log.Id);
    }

    /// <summary>
    /// Envía el aviso de email: dos tokens de un solo uso (confirmar y cancelar),
    /// la plantilla del recordatorio con sus variables y el HTML del layout. Un
    /// fallo del proveedor queda en el registro como <c>failed</c> con el error
    /// recortado, sin relanzar: el aviso no se reintenta solo.
    /// </summary>
    private async Task<ReminderDueOutcome> SendEmailAsync(
        int appointmentId, ReminderConfiguration configuration, ReminderLog log, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        try
        {
            // Con las clienta y la empleada: las variables necesitan sus nombres.
            var appointment = (await _appointments.GetDetailAsync(appointmentId, cancellationToken))
                ?? throw new InvalidOperationException("La cita ya no existe para enviar el recordatorio.");
            var organization = (await _organizations.GetCurrentAsync(cancellationToken))
                ?? throw new InvalidOperationException("No hay centro resuelto para enviar el recordatorio.");
            var settings = await _settings.GetCurrentAsync(cancellationToken) ?? new OrganizationSettings();

            var (confirmToken, confirmPlain) = ConfirmationTokenFactory.Create(
                appointmentId, ConfirmationTokenActions.Confirm, now);
            var (cancelToken, cancelPlain) = ConfirmationTokenFactory.Create(
                appointmentId, ConfirmationTokenActions.Cancel, now);
            _reminders.AddConfirmationToken(confirmToken);
            _reminders.AddConfirmationToken(cancelToken);

            var variables = ReminderEmailVariables.Build(
                appointment, organization.Name, _app.Value.FrontendBaseUrl, confirmPlain, cancelPlain);
            var subject = MessageTemplateRenderer.Render(
                configuration.MessageTemplate.Subject ?? string.Empty, variables, htmlEncode: false);
            var body = MessageTemplateRenderer.Render(
                configuration.MessageTemplate.Body, variables, htmlEncode: false);
            var html = ReminderEmailLayout.Render(
                organization.Name, body, variables["confirmUrl"], variables["cancelUrl"], settings.CancellationHoursThreshold);

            await _email.SendAsync(new EmailMessage
            {
                To = appointment.Customer.Email,
                Subject = subject,
                Body = html,
                IsHtml = true,
            }, cancellationToken);

            log.Status = ReminderLogStatuses.Sent;
            log.SentAt = now;
            log.UpdatedAt = now;
            await _reminders.SaveChangesAsync(cancellationToken);

            return new ReminderDueOutcome(ReminderDueOutcomes.Sent, log.Id);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.Status = ReminderLogStatuses.Failed;
            log.ErrorMessage = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
            log.UpdatedAt = now;
            await _reminders.SaveChangesAsync(cancellationToken);

            _logger.LogError(
                ex, "No se ha podido enviar el recordatorio {ReminderLogId} de la cita {AppointmentId} por email",
                log.Id, appointmentId);

            return new ReminderDueOutcome(ReminderDueOutcomes.Failed, log.Id);
        }
    }

    /// <summary>
    /// Envía el aviso de WhatsApp por el proveedor que el centro ha elegido (H-51):
    /// dos tokens de un solo uso (confirmar y cancelar), la plantilla del recordatorio
    /// sin codificar HTML y los dos enlaces a continuación, con el nombre y los
    /// parámetros de la plantilla de Meta. Sin proveedor o sin teléfono válido queda
    /// <c>failed</c> sin crear enlaces; un fallo del proveedor queda <c>failed</c>
    /// con el error recortado, sin relanzar: el aviso no se reintenta solo.
    /// </summary>
    private async Task<ReminderDueOutcome> SendWhatsAppAsync(
        int appointmentId, ReminderConfiguration configuration, ReminderLog log, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        try
        {
            // El remitente es el del centro; sin él no se crea ningún enlace ni
            // se llama a nadie.
            var sender = await _whatsApp.ResolveAsync(cancellationToken)
                ?? throw new InvalidOperationException("El centro no tiene proveedor de WhatsApp configurado.");

            // Con la clienta: la plantilla necesita su nombre y el destino su teléfono.
            var appointment = (await _appointments.GetDetailAsync(appointmentId, cancellationToken))
                ?? throw new InvalidOperationException("La cita ya no existe para enviar el recordatorio.");
            var phone = PhoneNumbers.ToE164(appointment.Customer.Phone)
                ?? throw new InvalidOperationException("La clienta no tiene un teléfono válido para WhatsApp.");
            var organization = (await _organizations.GetCurrentAsync(cancellationToken))
                ?? throw new InvalidOperationException("No hay centro resuelto para enviar el recordatorio.");

            var (confirmToken, confirmPlain) = ConfirmationTokenFactory.Create(
                appointmentId, ConfirmationTokenActions.Confirm, now);
            var (cancelToken, cancelPlain) = ConfirmationTokenFactory.Create(
                appointmentId, ConfirmationTokenActions.Cancel, now);
            _reminders.AddConfirmationToken(confirmToken);
            _reminders.AddConfirmationToken(cancelToken);

            var variables = ReminderEmailVariables.Build(
                appointment, organization.Name, _app.Value.FrontendBaseUrl, confirmPlain, cancelPlain);

            // Sin codificar HTML: los nombres salen tal cual en un mensaje de texto,
            // y los dos enlaces van detrás del texto de la plantilla.
            var text = MessageTemplateRenderer.Render(
                configuration.MessageTemplate.Body, variables, htmlEncode: false);
            text += $"\n\n{variables["confirmUrl"]}\n{variables["cancelUrl"]}";

            // La plantilla de Meta: su nombre y, en el orden que declara, el valor
            // de sus variables.
            var template = configuration.MessageTemplate;
            IReadOnlyList<string> parameters = string.IsNullOrWhiteSpace(template.ExternalTemplateVariables)
                ? []
                : template.ExternalTemplateVariables
                    .Split(',', StringSplitOptions.TrimEntries)
                    .Select(key => variables.GetValueOrDefault(key) ?? string.Empty)
                    .ToList();

            var result = await sender.SendAsync(
                appointment.OrganizationId,
                new WhatsAppMessage(phone, text, template.ExternalTemplateName, parameters),
                cancellationToken);

            if (result.Success)
            {
                log.Status = ReminderLogStatuses.Sent;
                log.SentAt = now;
                log.ExternalMessageId = result.ExternalMessageId;
                log.UpdatedAt = now;
                await _reminders.SaveChangesAsync(cancellationToken);

                return new ReminderDueOutcome(ReminderDueOutcomes.Sent, log.Id);
            }

            MarkFailed(log, result.Error, now);
            await _reminders.SaveChangesAsync(cancellationToken);

            _logger.LogError(
                "No se ha podido enviar el recordatorio {ReminderLogId} de la cita {AppointmentId} por WhatsApp: {Error}",
                log.Id, appointmentId, log.ErrorMessage);

            return new ReminderDueOutcome(ReminderDueOutcomes.Failed, log.Id);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            MarkFailed(log, ex.Message, now);
            await _reminders.SaveChangesAsync(cancellationToken);

            _logger.LogError(
                ex, "No se ha podido enviar el recordatorio {ReminderLogId} de la cita {AppointmentId} por WhatsApp",
                log.Id, appointmentId);

            return new ReminderDueOutcome(ReminderDueOutcomes.Failed, log.Id);
        }
    }

    /// <summary>
    /// Marca el aviso como <c>failed</c> con el motivo recortado a 500, como el
    /// email; sin motivo del proveedor, un fijo.
    /// </summary>
    private static void MarkFailed(ReminderLog log, string? error, DateTime now)
    {
        log.Status = ReminderLogStatuses.Failed;
        var message = string.IsNullOrWhiteSpace(error)
            ? "El proveedor de WhatsApp no ha devuelto el motivo del fallo."
            : error;
        log.ErrorMessage = message.Length > 500 ? message[..500] : message;
        log.UpdatedAt = now;
    }

    /// <summary>Un envío por canal: <c>both</c> son dos (H-49).</summary>
    private static IReadOnlyCollection<string> ChannelsOf(ReminderConfiguration configuration) =>
        configuration.Channel == ReminderChannels.Both
            ? ReminderChannels.Single
            : new[] { configuration.Channel };
}
