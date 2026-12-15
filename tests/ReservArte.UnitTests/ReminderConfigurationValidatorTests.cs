using AwesomeAssertions;
using ReservArte.Application.DTOs.Reminders;
using ReservArte.Application.Validators.Reminders;
using ReservArte.Domain.Entities;
using Xunit;

namespace ReservArte.UnitTests;

/// <summary>Validación de la configuración de recordatorio (RA-869d7f5wx).</summary>
public class ReminderConfigurationValidatorTests
{
    private static readonly UpdateReminderConfigurationRequestValidator Validator = new();

    [Theory]
    [InlineData(1)]
    [InlineData(168)]
    public void Las_horas_van_de_1_a_168(int hours)
    {
        var request = new UpdateReminderConfigurationRequest(
            HoursBeforeAppointment: hours,
            Channel: ReminderChannels.Email,
            IsActive: true,
            AllowedSendStartTime: null,
            AllowedSendEndTime: null
        );

        Validator.Validate(request).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(169)]
    public void Las_horas_fuera_del_rango_se_rechazan(int hours)
    {
        var request = new UpdateReminderConfigurationRequest(
            HoursBeforeAppointment: hours,
            Channel: ReminderChannels.Email,
            IsActive: true,
            AllowedSendStartTime: null,
            AllowedSendEndTime: null
        );

        var error = Validator.Validate(request).Errors.Should().ContainSingle().Subject;

        error.PropertyName.Should().Be(nameof(UpdateReminderConfigurationRequest.HoursBeforeAppointment));
        error.ErrorCode.Should().Be(UpdateReminderConfigurationRequestValidator.HoursOutOfRangeCode);
    }

    [Fact]
    public void Un_canal_fuera_del_catalogo_se_rechaza()
    {
        var request = new UpdateReminderConfigurationRequest(
            HoursBeforeAppointment: 24,
            Channel: "sms",
            IsActive: true,
            AllowedSendStartTime: null,
            AllowedSendEndTime: null
        );

        var error = Validator.Validate(request).Errors.Should().ContainSingle().Subject;

        error.PropertyName.Should().Be(nameof(UpdateReminderConfigurationRequest.Channel));
        error.ErrorCode.Should().Be(UpdateReminderConfigurationRequestValidator.ChannelNotInCatalogCode);
    }

    [Fact]
    public void Una_franja_con_una_sola_hora_se_rechaza()
    {
        var request = new UpdateReminderConfigurationRequest(
            HoursBeforeAppointment: 24,
            Channel: ReminderChannels.Email,
            IsActive: true,
            AllowedSendStartTime: new TimeOnly(9, 0),
            AllowedSendEndTime: null
        );

        var error = Validator.Validate(request).Errors.Should().ContainSingle().Subject;

        error.PropertyName.Should().Be(nameof(UpdateReminderConfigurationRequest.AllowedSendStartTime));
        error.ErrorCode.Should().Be(UpdateReminderConfigurationRequestValidator.InvalidTimeRangeCode);
    }

    [Fact]
    public void El_fin_de_la_franja_debe_ser_posterior_al_inicio()
    {
        var request = new UpdateReminderConfigurationRequest(
            HoursBeforeAppointment: 24,
            Channel: ReminderChannels.Email,
            IsActive: true,
            AllowedSendStartTime: new TimeOnly(15, 0),
            AllowedSendEndTime: new TimeOnly(9, 0) // Antes que el inicio
        );

        var errors = Validator.Validate(request).Errors;
        errors.Should().ContainSingle();
        var error = errors.First();

        // La validación se aplica al campo AllowedSendStartTime, pero la regla es sobre ambas horas
        // Por eso comprobamos que se haya lanzado el error correcto (no nos importa qué campo lo dispare)
        error.ErrorCode.Should().Be(UpdateReminderConfigurationRequestValidator.InvalidTimeRangeCode);
    }

    [Fact]
    public void Una_peticion_correcta_supera_la_validacion()
    {
        var request = new UpdateReminderConfigurationRequest(
            HoursBeforeAppointment: 48,
            Channel: ReminderChannels.Both,
            IsActive: true,
            AllowedSendStartTime: new TimeOnly(9, 0),
            AllowedSendEndTime: new TimeOnly(18, 0)
        );

        Validator.Validate(request).IsValid.Should().BeTrue();
    }
}
