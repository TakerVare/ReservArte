using AwesomeAssertions;
using ReservArte.Infrastructure.Services;
using Xunit;

namespace ReservArte.UnitTests;

public class ConfirmationTokenFactoryTests
{
    private static readonly DateTime Now = new(2026, 12, 15, 10, 30, 0, DateTimeKind.Utc);

    [Fact]
    public void El_token_en_claro_tiene_43_caracteres_url_seguros()
    {
        var (_, plainToken) = ConfirmationTokenFactory.Create(123, "confirm", Now);

        plainToken.Should().HaveLength(43).And.MatchRegex(@"^[A-Za-z0-9_-]+$");
    }

    [Fact]
    public void La_entidad_guarda_el_hash_de_64_caracteres_y_no_el_token()
    {
        var (entity, plainToken) = ConfirmationTokenFactory.Create(123, "confirm", Now);

        entity.Token.Should().MatchRegex(@"^[a-f0-9]{64}$");
        entity.Token.Should().NotContain(plainToken);
    }

    [Fact]
    public void Hash_de_un_token_es_igual_al_token_guardado_en_la_entidad()
    {
        var (entity, plainToken) = ConfirmationTokenFactory.Create(123, "confirm", Now);

        ConfirmationTokenFactory.Hash(plainToken).Should().Be(entity.Token);
    }

    [Fact]
    public void Hash_es_el_SHA256_del_texto_UTF8()
    {
        // Vector conocido de SHA-256 para "abc" (FIPS 180-2)
        ConfirmationTokenFactory.Hash("abc").Should()
            .Be("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad");
    }

    [Theory]
    [InlineData("no-es-un-token!!")]
    [InlineData("a")]
    [InlineData("")]
    [InlineData("¡Hola!")]
    [InlineData("1234567890")]
    public void Hash_con_entrada_que_no_es_base64_devuelve_64_caracteres_hexadecimales_sin_lanzar(string input)
    {
        ConfirmationTokenFactory.Hash(input).Should().MatchRegex(@"^[a-f0-9]{64}$");
    }

    [Fact]
    public void Caduca_a_las_48_horas()
    {
        var (entity, _) = ConfirmationTokenFactory.Create(123, "confirm", Now);

        entity.ExpiresAt.Should().Be(Now.AddHours(48));
    }

    [Fact]
    public void Fecha_de_creacion_es_exacta()
    {
        var (entity, _) = ConfirmationTokenFactory.Create(123, "confirm", Now);

        entity.CreatedAt.Should().Be(Now);
    }

    [Fact]
    public void Dos_tokens_seguidos_son_distintos()
    {
        var (primera, primerToken) = ConfirmationTokenFactory.Create(123, "confirm", Now);
        var (segunda, segundoToken) = ConfirmationTokenFactory.Create(123, "confirm", Now);

        primerToken.Should().NotBe(segundoToken);
        primera.Token.Should().NotBe(segunda.Token);
    }

    [Fact]
    public void Una_accion_desconocida_lanza_ArgumentException()
    {
        var act = () => ConfirmationTokenFactory.Create(123, "invalid-action", Now);

        act.Should().Throw<ArgumentException>().WithMessage("*Acción no válida*");
    }
}
