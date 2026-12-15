using AwesomeAssertions;
using ReservArte.Infrastructure.Services;
using Xunit;

namespace ReservArte.UnitTests;

public class PhoneNumbersTests
{
    [Theory]
    [InlineData("600 123 456", "+34600123456")]
    [InlineData("+34 600-123-456", "+34600123456")]
    [InlineData("0034600123456", "+34600123456")]
    [InlineData("(+44) 20 7946 0958", "+442079460958")]
    [InlineData("600.123.456", "+34600123456")]
    public void Normaliza_a_E164(string input, string expected)
    {
        PhoneNumbers.ToE164(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("abc")]
    [InlineData("12")]
    [InlineData("+")]
    [InlineData("600123")]          // local de 6 dígitos: no se le pone +34
    [InlineData("12345678")]        // local de 8 dígitos
    [InlineData("6001234567")]      // local de 10 dígitos
    [InlineData("600+123456")]      // «+» en medio
    [InlineData("600 123 45a")]     // letras
    [InlineData("+1234567")]        // 7 dígitos con prefijo
    [InlineData("+1234567890123456")] // 16 dígitos
    public void Devuelve_null_si_no_es_un_telefono(string? input)
    {
        PhoneNumbers.ToE164(input).Should().BeNull();
    }
}
