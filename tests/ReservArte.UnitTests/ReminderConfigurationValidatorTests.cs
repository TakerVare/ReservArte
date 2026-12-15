using AwesomeAssertions;
using ReservArte.Application.DTOs.Reminders;
using ReservArte.Application.Validators.Reminders;
using ReservArte.Domain.Entities;
using Xunit;

namespace ReservArte.UnitTests;

/// <summary>Validación de la edición de un recordatorio del centro (F4c, `869d7f6aa`).</summary>
public class ReminderConfigurationValidatorTests
{
    private static readonly UpdateReminderConfigurationRequestValidator Validator = new();

    private static UpdateReminderConfigurationRequest Request(int hours = 24, string channel = ReminderChannels.Email,
        TimeOnly? start = null, TimeOnly? end = null) => new(hours, channel, true, start, end);

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(168, true)]
    [InlineData(169, false)]
    public void Las_horas_van_de_1_a_168(int hours, bool valid)
    {
        var result = Validator.Validate(Request(hours));

        result.IsValid.Should().Be(valid);
        if (!valid)
        {
            var error = result.Errors.Should().ContainSingle().Subject;
            error.PropertyName.Should().Be(nameof(UpdateReminderConfigurationRequest.HoursBeforeAppointment));
            error.ErrorCode.Should().Be(UpdateReminderConfigurationRequestValidator.HoursOutOfRangeCode);
        }
    }

    [Fact]
    public void Un_canal_fuera_del_catalogo_se_rechaza()
    {
        var error = Validator.Validate(Request(channel: "sms")).Errors.Should().ContainSingle().Subject;

        error.PropertyName.Should().Be(nameof(UpdateReminderConfigurationRequest.Channel));
        error.ErrorCode.Should().Be(UpdateReminderConfigurationRequestValidator.ChannelNotInCatalogCode);
    }

    [Theory]
    [InlineData(9, null)]
    [InlineData(null, 18)]
    public void Una_franja_con_una_sola_hora_se_rechaza(int? startHour, int? endHour)
    {
        var request = Request(start: startHour is null ? null : new TimeOnly(startHour.Value, 0),
            end: endHour is null ? null : new TimeOnly(endHour.Value, 0));

        var error = Validator.Validate(request).Errors.Should().ContainSingle().Subject;

        error.PropertyName.Should().Be(nameof(UpdateReminderConfigurationRequest.AllowedSendStartTime));
        error.ErrorCode.Should().Be(UpdateReminderConfigurationRequestValidator.InvalidTimeRangeCode);
    }

    [Theory]
    [InlineData(15, 9)]
    [InlineData(9, 9)]
    public void El_fin_de_la_franja_debe_ser_posterior_al_inicio(int startHour, int endHour)
    {
        var request = Request(start: new TimeOnly(startHour, 0), end: new TimeOnly(endHour, 0));

        var error = Validator.Validate(request).Errors.Should().ContainSingle().Subject;

        error.PropertyName.Should().Be(nameof(UpdateReminderConfigurationRequest.AllowedSendStartTime));
        error.ErrorCode.Should().Be(UpdateReminderConfigurationRequestValidator.InvalidTimeRangeCode);
    }

    [Fact]
    public void Una_peticion_correcta_supera_la_validacion()
    {
        Validator.Validate(Request(48, ReminderChannels.Both, new TimeOnly(9, 0), new TimeOnly(18, 0)))
            .IsValid.Should().BeTrue();
        Validator.Validate(Request()).IsValid.Should().BeTrue();
    }
}
