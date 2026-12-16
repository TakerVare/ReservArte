using System.Net;
using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ReservArte.Domain.Entities;
using ReservArte.IntegrationTests.Infrastructure;
using ReservArte.Shared.Api;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Contrato de <c>mfa/verify</c>: código incorrecto con ticket válido → 400
/// <c>AUTH_MFA_INVALID</c>; ticket inválido o caducado → 401 <c>AUTH_INVALID_CREDENTIALS</c>.
/// Instancia propia de la API: el límite de verify (20/h) es de toda la batería.
/// </summary>
[Collection(ApiCollection.Name)]
public class AuthMfaVerifyContractTests(ApiFactory factory)
{
    private const string Auth = "/api/v1/auth";

    private static WebApplicationFactory<Program>? _api;

    private WebApplicationFactory<Program> Api => _api ??= factory.WithWebHostBuilder(_ => { });

    [Fact]
    public async Task Un_codigo_incorrecto_con_ticket_valido_da_400_AUTH_MFA_INVALID()
    {
        var org = await factory.CreateOrganizationAsync();
        var employee = await factory.CreateEmployeeAsync(org, Roles.Admin);
        await using (var scope = factory.CreateTenantScope(org))
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            var user = (await users.FindByIdAsync(employee.Id.ToString()))!;
            await users.ResetAuthenticatorKeyAsync(user);
            (await users.SetTwoFactorEnabledAsync(user, true)).Succeeded.Should().BeTrue();
        }

        var ticket = await factory.MfaTicketForAsync(org, employee.Id);

        var result = await Api.SendAsync(HttpMethod.Post, $"{Auth}/mfa/verify", org, token: null,
            new { mfaTicket = ticket, code = "000000" });

        result.Status.Should().Be(HttpStatusCode.BadRequest);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.AuthMfaInvalid);
    }

    [Fact]
    public async Task Un_ticket_inventado_da_401_AUTH_INVALID_CREDENTIALS()
    {
        var result = await Api.SendAsync(HttpMethod.Post, $"{Auth}/mfa/verify", TestData.OrgA, token: null,
            new { mfaTicket = "ticket-inventado", code = "123456" });

        result.Status.Should().Be(HttpStatusCode.Unauthorized);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.AuthInvalidCredentials);
    }
}
