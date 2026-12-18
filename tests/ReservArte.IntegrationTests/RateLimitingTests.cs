using System.Net;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using ReservArte.IntegrationTests.Infrastructure;
using ReservArte.Shared.Api;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Límites de peticiones de registro y globales (vol. 1 §4.4.3). Cada test usa su variante de
/// la API con límites bajos: el contador vive en sus servicios y no afecta al resto de tests.
/// </summary>
[Collection(ApiCollection.Name)]
public class RateLimitingTests(ApiFactory factory)
{
    [Fact]
    public async Task Pasado_el_limite_de_registro_da_429()
    {
        await using var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:RegisterPerDay", "2"));
        var body = new { email = "no-es-un-email" };

        var statuses = new List<HttpStatusCode>();
        ApiResult last = null!;
        for (var i = 0; i < 3; i++)
        {
            last = await limited.SendAsync(HttpMethod.Post, "/api/v1/auth/register", TestData.OrgA, token: null, body);
            statuses.Add(last.Status);
        }

        statuses.Take(2).Should().NotContain(HttpStatusCode.TooManyRequests);
        last.Status.Should().Be(HttpStatusCode.TooManyRequests);
        last.ErrorCode.Should().Be(ErrorCodes.GenRateLimited);
    }

    [Fact]
    public async Task Pasado_el_limite_global_da_429_con_envelope()
    {
        await using var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:GlobalPerMinute", "3"));

        var statuses = new List<HttpStatusCode>();
        ApiResult last = null!;
        for (var i = 0; i < 4; i++)
        {
            last = await limited.SendAsync(HttpMethod.Get, "/api/v1/no-existe", TestData.OrgA, token: null);
            statuses.Add(last.Status);
        }

        statuses.Take(3).Should().NotContain(HttpStatusCode.TooManyRequests);
        last.Status.Should().Be(HttpStatusCode.TooManyRequests);
        last.ShouldBeEnvelope(success: false);
        last.ErrorCode.Should().Be(ErrorCodes.GenRateLimited);
    }

    [Fact]
    public async Task El_health_no_cuenta_para_el_limite_global()
    {
        await using var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:GlobalPerMinute", "2"));

        for (var i = 0; i < 5; i++)
        {
            var health = await limited.SendAsync(HttpMethod.Get, "/health", organizationId: null, token: null);
            health.Status.Should().NotBe(HttpStatusCode.TooManyRequests);
        }

        var api = await limited.SendAsync(HttpMethod.Get, "/api/v1/no-existe", TestData.OrgA, token: null);
        api.Status.Should().NotBe(HttpStatusCode.TooManyRequests);
    }
}
