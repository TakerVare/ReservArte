using FluentValidation;
using ReservArte.Application.DTOs.Reminders;
using ReservArte.Domain.Entities;

namespace ReservArte.Application.Validators.Reminders;

/// <summary>
/// Edición de un recordatorio del centro (F4c, `869d7f6aa`): antelación, canal y franja de envío.
/// </summary>
public class UpdateReminderConfigurationRequestValidator : AbstractValidator<UpdateReminderConfigurationRequest>
{
    public const string HoursOutOfRangeCode = "HoursOutOfRange";
    public const string ChannelNotInCatalogCode = "ChannelNotInCatalog";
    public const string InvalidTimeRangeCode = "InvalidTimeRange";

    public UpdateReminderConfigurationRequestValidator()
    {
        RuleFor(x => x.HoursBeforeAppointment)
            .Cascade(CascadeMode.Stop)
            .InclusiveBetween(1, 168)
            .WithErrorCode(HoursOutOfRangeCode)
            .WithMessage("La antelación debe estar entre 1 y 168 horas.");

        RuleFor(x => x.Channel)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("El canal es obligatorio.")
            .Must(BeValidChannel)
                .WithErrorCode(ChannelNotInCatalogCode)
                .WithMessage("El canal debe ser uno de los valores válidos: email, whatsapp o both.");

        RuleFor(x => x.AllowedSendStartTime)
            .Cascade(CascadeMode.Stop)
            .Must((request, startTime) =>
            {
                // Si solo se proporciona una hora, se rechaza
                if (startTime is not null && request.AllowedSendEndTime is null)
                    return false;
                if (startTime is null && request.AllowedSendEndTime is not null)
                    return false;

                // Si ambas son nulas, es válido (no hay franja)
                if (startTime is null && request.AllowedSendEndTime is null)
                    return true;

                // Si ambas están definidas, la final debe ser posterior a la inicial
                return request.AllowedSendEndTime > startTime;
            })
            .WithErrorCode(InvalidTimeRangeCode)
            .WithMessage("Si se especifica una franja de envío, se deben indicar ambas horas y la hora final debe ser posterior a la inicial.");
    }

    private static bool BeValidChannel(string? channel) =>
        channel is not null
        && ReminderChannels.All.Contains(channel);
}
