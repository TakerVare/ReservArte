using System.Security.Cryptography;
using AwesomeAssertions;
using Microsoft.AspNetCore.DataProtection;
using ReservArte.Infrastructure.Services;
using Xunit;

namespace ReservArte.UnitTests;

/// <summary>
/// Cifrado de secretos de los centros con Data Protection (`1an3cktg5xg`, H-62): ida y vuelta, el
/// texto cifrado no contiene el secreto y lo manipulado, lo de otro propósito o lo de otras claves
/// no se descifra.
/// </summary>
public class DataProtectionSecretProtectorTests
{
    private const string Token = "EAAG-token-de-meta-en-claro-123";

    private readonly EphemeralDataProtectionProvider _provider = new();

    [Fact]
    public void Ida_y_vuelta_devuelve_el_secreto_y_el_cifrado_no_lo_contiene()
    {
        var protector = new DataProtectionSecretProtector(_provider);

        var protectedText = protector.Protect(Token);

        protectedText.Should().NotBeNullOrEmpty().And.NotContain(Token);
        protector.Unprotect(protectedText).Should().Be(Token);
    }

    [Fact]
    public void Dos_cifrados_del_mismo_secreto_son_distintos()
    {
        var protector = new DataProtectionSecretProtector(_provider);

        protector.Protect(Token).Should().NotBe(protector.Protect(Token));
    }

    [Fact]
    public void Un_texto_manipulado_lanza()
    {
        var protector = new DataProtectionSecretProtector(_provider);
        var protectedText = protector.Protect(Token);
        var manipulado = protectedText[..^4] + (protectedText[^4] == 'A' ? 'B' : 'A') + protectedText[^3..];

        var act = () => protector.Unprotect(manipulado);

        act.Should().Throw<CryptographicException>();
    }

    [Fact]
    public void Lo_cifrado_con_otro_proposito_no_se_descifra()
    {
        var ajeno = _provider.CreateProtector("Microsoft.AspNetCore.Identity").Protect(Token);

        var act = () => new DataProtectionSecretProtector(_provider).Unprotect(ajeno);

        act.Should().Throw<CryptographicException>();
    }

    [Fact]
    public void Lo_cifrado_con_otras_claves_no_se_descifra()
    {
        var deOtraInstalacion = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider()).Protect(Token);

        var act = () => new DataProtectionSecretProtector(_provider).Unprotect(deOtraInstalacion);

        act.Should().Throw<CryptographicException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Un_texto_vacio_se_rechaza(string? texto)
    {
        var protector = new DataProtectionSecretProtector(_provider);

        protector.Invoking(p => p.Protect(texto!)).Should().Throw<ArgumentException>();
        protector.Invoking(p => p.Unprotect(texto!)).Should().Throw<ArgumentException>();
    }
}
