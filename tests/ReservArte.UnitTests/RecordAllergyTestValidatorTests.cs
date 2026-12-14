using AwesomeAssertions;
using ReservArte.Application.DTOs.Customers;
using ReservArte.Application.Validators.Customers;
using ReservArte.Application.Validators.Employees;
using Xunit;

namespace ReservArte.UnitTests;

public class RecordAllergyTestValidatorTests
{
    [Fact]
    public void Una_fecha_en_UTC_es_valida()
    {
        var request = new RecordAllergyTestRequest
        {
            TestedAt = new DateTime(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc)
        };

        var result = new RecordAllergyTestRequestValidator().Validate(request);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Una_fecha_sin_zona_da_MissingTimeZone()
    {
        var request = new RecordAllergyTestRequest
        {
            TestedAt = new DateTime(2026, 1, 15, 10, 0, 0, DateTimeKind.Unspecified)
        };

        var result = new RecordAllergyTestRequestValidator().Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle();
        result.Errors[0].ErrorCode.Should().Be(CreateEmployeeExceptionRequestValidator.MissingZoneCode);
    }

    [Fact]
    public void Una_fecha_local_da_MissingTimeZone()
    {
        var request = new RecordAllergyTestRequest
        {
            TestedAt = new DateTime(2026, 1, 15, 10, 0, 0, DateTimeKind.Local)
        };

        var result = new RecordAllergyTestRequestValidator().Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle();
        result.Errors[0].ErrorCode.Should().Be(CreateEmployeeExceptionRequestValidator.MissingZoneCode);
    }

    [Fact]
    public void Sin_fecha_no_es_valido()
    {
        var request = new RecordAllergyTestRequest
        {
            TestedAt = default
        };

        var result = new RecordAllergyTestRequestValidator().Validate(request);

        result.IsValid.Should().BeFalse();
        // Cuando la fecha es default (01/01/0001), se validan dos reglas:
        // 1. La fecha no puede estar vacía
        // 2. La fecha debe incluir zona horaria
        result.Errors.Count.Should().Be(2);
        result.Errors[0].ErrorMessage.Should().Contain("Indica cuándo se hizo la prueba.");
    }
}
