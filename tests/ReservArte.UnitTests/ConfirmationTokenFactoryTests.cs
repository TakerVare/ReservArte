using System;
using System.Security.Cryptography;

using AwesomeAssertions;
using ReservArte.Infrastructure.Services;
using Xunit;

namespace ReservArte.UnitTests;

public class ConfirmationTokenFactoryTests
{
    [Fact]
    public void El_token_en_claro_tiene_43_caracteres_url_seguros()
    {
        // Arrange
        var now = DateTime.UtcNow;

        // Act
        var (entity, plainToken) = ConfirmationTokenFactory.Create(123, "confirm", now);

        // Assert
        plainToken.Should().HaveLength(43);
        plainToken.Should().MatchRegex(@"^[a-zA-Z0-9_-]+$");
    }

    [Fact]
    public void La_entidad_guarda_el_hash_de_64_caracteres_y_no_el_token()
    {
        // Arrange
        var now = DateTime.UtcNow;

        // Act
        var (entity, plainToken) = ConfirmationTokenFactory.Create(123, "confirm", now);

        // Assert
        entity.Token.Should().HaveLength(64);
        entity.Token.Should().MatchRegex(@"^[a-f0-9]+$");
        entity.Token.Should().NotContain(plainToken);
    }

    [Fact]
    public void Hash_de_un_token_es_igual_al_token_guardado_en_la_entidad()
    {
        // Arrange
        var now = DateTime.UtcNow;

        // Act
        var (entity, plainToken) = ConfirmationTokenFactory.Create(123, "confirm", now);
        var hashResult = ConfirmationTokenFactory.Hash(plainToken);

        // Assert
        entity.Token.Should().Be(hashResult);
    }

    [Fact]
    public void Hash_con_entrada_que_no_es_base64_devuelve_64_caracteres_hexadecimales_sin_lanzar()
    {
        // Arrange
        var testInputs = new[] { "no-es-un-token!!", "a", "", "¡Hola!", "1234567890" };

        // Act & Assert
        foreach (var input in testInputs)
        {
            var hashResult = ConfirmationTokenFactory.Hash(input);
            hashResult.Should().HaveLength(64);
            hashResult.Should().MatchRegex(@"^[a-f0-9]+$");
        }
    }

    [Fact]
    public void Caduca_a_las_48_horas()
    {
        // Arrange
        var now = DateTime.UtcNow;

        // Act
        var (entity, plainToken) = ConfirmationTokenFactory.Create(123, "confirm", now);

        // Assert
        entity.ExpiresAt.Should().BeCloseTo(now.AddHours(48), TimeSpan.FromMinutes(1));
    }

    [Fact]
    public void Fecha_de_creacion_es_exacta()
    {
        // Arrange
        var now = DateTime.UtcNow;

        // Act
        var (entity, plainToken) = ConfirmationTokenFactory.Create(123, "confirm", now);

        // Assert
        entity.CreatedAt.Should().BeCloseTo(now, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public void Dos_tokens_seguidos_son_distintos()
    {
        // Arrange
        var now = DateTime.UtcNow;

        // Act
        var (entity1, plainToken1) = ConfirmationTokenFactory.Create(123, "confirm", now);
        var (entity2, plainToken2) = ConfirmationTokenFactory.Create(123, "confirm", now);

        // Assert
        entity1.Token.Should().NotBe(entity2.Token);
        plainToken1.Should().NotBe(plainToken2);
    }

    [Fact]
    public void Una_accion_desconocida_lanza_ArgumentException()
    {
        // Arrange
        var now = DateTime.UtcNow;

        // Act & Assert
        var act = () => ConfirmationTokenFactory.Create(123, "invalid-action", now);

        act.Should().Throw<ArgumentException>()
            .WithMessage("*Acción no válida*");
    }
}
