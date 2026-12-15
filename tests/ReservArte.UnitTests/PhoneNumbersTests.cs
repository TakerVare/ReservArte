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
    public void Normaliza_a_E164(string input, string expected)
    {
        PhoneNumbers.ToE164(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("abc")]
    [InlineData("12")]
    public void Devuelve_null_si_no_es_un_telefono(string input)
    {
        PhoneNumbers.ToE164(input).Should().BeNull();
    }
}
