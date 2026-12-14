using AwesomeAssertions;
using ReservArte.Application.DTOs.Appointments;
using ReservArte.Application.Validators.Appointments;
using Xunit;

namespace ReservArte.UnitTests;

public class CancelAppointmentValidatorTests
{
    [Fact]
    public void Sin_motivo_es_valido() =>
        new CancelAppointmentRequestValidator()
            .Validate(new CancelAppointmentRequest { Reason = null })
            .IsValid.Should().BeTrue();

    [Fact]
    public void Un_motivo_de_500_caracteres_es_valido() =>
        new CancelAppointmentRequestValidator()
            .Validate(new CancelAppointmentRequest { Reason = new string('a', 500) })
            .IsValid.Should().BeTrue();

    [Fact]
    public void Un_motivo_de_501_caracteres_no_es_valido() =>
        new CancelAppointmentRequestValidator()
            .Validate(new CancelAppointmentRequest { Reason = new string('a', 501) })
            .IsValid.Should().BeFalse();
}
