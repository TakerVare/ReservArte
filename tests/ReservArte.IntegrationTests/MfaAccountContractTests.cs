using System.Net;
using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using ReservArte.Domain.Entities;
using ReservArte.IntegrationTests.Infrastructure;
using ReservArte.Shared.Api;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Contrato de <c>account/mfa/enable|confirm|disable</c>: fija los status y códigos
/// actuales del flujo del segundo factor.
/// </summary>
[Collection(ApiCollection.Name)]
public class MfaAccountContractTests(ApiFactory factory)
{
    private const string Mfa = "/api/v1/account/mfa";

    private async Task<(Guid Org, int UserId, string Token)> NewUserAsync()
    {
        var org = await factory.CreateOrganizationAsync();
        var employee = await factory.CreateEmployeeAsync(org, Roles.Admin);
        return (org, employee.Id, await factory.TokenForAsync(org, employee.Id));
    }

    private async Task<string> CurrentCodeAsync(Guid org, int userId)
    {
        await using var scope = factory.CreateTenantScope(org);
        var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var user = (await users.FindByIdAsync(userId.ToString()))!;
        var key = (await users.GetAuthenticatorKeyAsync(user))!;
        return Totp(key);
    }

    // TOTP RFC 6238 (SHA-1, 30 s, 6 dígitos) con la clave en base32 de Identity: el
    // proveedor de autenticador no genera códigos, solo los verifica.
    private static string Totp(string base32Key)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bytes = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var c in base32Key.TrimEnd('=').ToUpperInvariant())
        {
            buffer = (buffer << 5) | alphabet.IndexOf(c);
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                bytes.Add((byte)(buffer >> bits));
                buffer &= (1 << bits) - 1;
            }
        }

        var step = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
        var counter = BitConverter.GetBytes(step);
        if (BitConverter.IsLittleEndian)
        {
            Array.Reverse(counter);
        }

        var hash = System.Security.Cryptography.HMACSHA1.HashData(bytes.ToArray(), counter);
        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16)
                     | (hash[offset + 2] << 8) | hash[offset + 3];
        return (binary % 1_000_000).ToString("D6");
    }

    private async Task<bool> TwoFactorEnabledAsync(Guid org, int userId)
    {
        await using var scope = factory.CreateTenantScope(org);
        var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        return (await users.FindByIdAsync(userId.ToString()))!.TwoFactorEnabled;
    }

    private Task<ApiResult> Post(Guid org, string? token, string action, object? body = null) =>
        factory.SendAsync(HttpMethod.Post, $"{Mfa}/{action}", org, token, body);

    [Fact]
    public async Task Enable_sin_token_da_401()
    {
        var org = await factory.CreateOrganizationAsync();

        var result = await Post(org, null, "enable");

        result.Status.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Enable_devuelve_200_con_uri_y_clave_sin_activar_el_2FA()
    {
        var (org, userId, token) = await NewUserAsync();

        var result = await Post(org, token, "enable");

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Data.GetProperty("otpauthUri").GetString().Should().StartWith("otpauth://totp/");
        result.Data.GetProperty("manualEntryKey").GetString().Should().NotBeNullOrEmpty();
        (await TwoFactorEnabledAsync(org, userId)).Should().BeFalse();
    }

    [Fact]
    public async Task Confirm_con_codigo_vacio_da_400_GEN_VALIDATION_FAILED()
    {
        var (org, _, token) = await NewUserAsync();

        var result = await Post(org, token, "confirm", new { code = "" });

        result.Status.Should().Be(HttpStatusCode.BadRequest);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.GenValidationFailed);
    }

    [Fact]
    public async Task Confirm_con_codigo_incorrecto_da_400_AUTH_INVALID_CREDENTIALS()
    {
        var (org, userId, token) = await NewUserAsync();
        (await Post(org, token, "enable")).Status.Should().Be(HttpStatusCode.OK);

        var result = await Post(org, token, "confirm", new { code = "000000" });

        result.Status.Should().Be(HttpStatusCode.BadRequest);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.AuthInvalidCredentials);
        (await TwoFactorEnabledAsync(org, userId)).Should().BeFalse();
    }

    [Fact]
    public async Task Confirm_con_codigo_correcto_activa_el_2FA_y_da_codigos_de_recuperacion()
    {
        var (org, userId, token) = await NewUserAsync();
        (await Post(org, token, "enable")).Status.Should().Be(HttpStatusCode.OK);

        var result = await Post(org, token, "confirm", new { code = await CurrentCodeAsync(org, userId) });

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Data.GetProperty("twoFactorEnabled").GetBoolean().Should().BeTrue();
        result.Data.GetProperty("recoveryCodes").GetArrayLength().Should().Be(10);
        (await TwoFactorEnabledAsync(org, userId)).Should().BeTrue();
    }

    [Fact]
    public async Task Enable_con_el_2FA_ya_activo_da_409_GEN_CONFLICT()
    {
        var (org, userId, token) = await NewUserAsync();
        await Post(org, token, "enable");
        await Post(org, token, "confirm", new { code = await CurrentCodeAsync(org, userId) });

        var result = await Post(org, token, "enable");

        result.Status.Should().Be(HttpStatusCode.Conflict);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.GenConflict);
    }

    [Fact]
    public async Task Disable_sin_el_2FA_activo_da_400_GEN_VALIDATION_FAILED()
    {
        var (org, _, token) = await NewUserAsync();

        var result = await Post(org, token, "disable", new { code = "123456" });

        result.Status.Should().Be(HttpStatusCode.BadRequest);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.GenValidationFailed);
    }

    [Fact]
    public async Task Disable_con_codigo_incorrecto_da_400_AUTH_INVALID_CREDENTIALS()
    {
        var (org, userId, token) = await NewUserAsync();
        await Post(org, token, "enable");
        await Post(org, token, "confirm", new { code = await CurrentCodeAsync(org, userId) });

        var result = await Post(org, token, "disable", new { code = "000000" });

        result.Status.Should().Be(HttpStatusCode.BadRequest);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.AuthInvalidCredentials);
        (await TwoFactorEnabledAsync(org, userId)).Should().BeTrue();
    }

    [Fact]
    public async Task Disable_con_codigo_correcto_desactiva_el_2FA()
    {
        var (org, userId, token) = await NewUserAsync();
        await Post(org, token, "enable");
        await Post(org, token, "confirm", new { code = await CurrentCodeAsync(org, userId) });

        var result = await Post(org, token, "disable", new { code = await CurrentCodeAsync(org, userId) });

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Data.GetProperty("twoFactorEnabled").GetBoolean().Should().BeFalse();
        (await TwoFactorEnabledAsync(org, userId)).Should().BeFalse();
    }
}
