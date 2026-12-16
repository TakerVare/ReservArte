using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Jobs;
using ReservArte.Infrastructure.Persistence;
using ReservArte.IntegrationTests.Infrastructure;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Limpieza de los tokens de los enlaces (`1an3cktfxwv`): el job borra, de todos los centros, los
/// caducados hace más de 7 días y los usados hace más de 7 días; los demás se quedan. Corre sin
/// petición, así que se resuelve en un scope sin tenant, como lo hará Hangfire. Tests de aceptación
/// escritos por Claude (H-69): el implementador no los modifica.
/// </summary>
[Collection(ApiCollection.Name)]
public class ConfirmationTokenCleanupTests(ApiFactory factory)
{
    private static string NewToken() => $"limpieza-{Guid.NewGuid():N}";

    /// <summary>Crea una cita en un centro nuevo y un token por cada (caducidad, uso) indicados.</summary>
    private async Task<(Guid Org, string[] Tokens)> CenterWithTokensAsync(
        params (TimeSpan ExpiresIn, TimeSpan? UsedAgo)[] tokens)
    {
        var org = await factory.CreateOrganizationAsync();
        var scene = await factory.CreateAppointmentSceneAsync(org);
        var appointment = await factory.CreateAppointmentAsync(
            org, scene.Employee, scene.Customer, new DateOnly(2031, 3, 3), new TimeOnly(10, 0), new TimeOnly(10, 45),
            AppointmentStatuses.Confirmed);

        await using var scope = factory.CreateTenantScope(org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;
        var created = tokens.Select(t => new ConfirmationToken
        {
            Token = NewToken(),
            OrganizationId = org,
            AppointmentId = appointment.Id,
            Action = ConfirmationTokenActions.Cancel,
            ExpiresAt = now + t.ExpiresIn,
            UsedAt = t.UsedAgo is { } ago ? now - ago : null,
            CreatedAt = now - TimeSpan.FromDays(30),
        }).ToArray();
        db.ConfirmationTokens.AddRange(created);
        await db.SaveChangesAsync();
        return (org, created.Select(t => t.Token).ToArray());
    }

    private async Task<string[]> RemainingAsync(Guid org, string[] tokens)
    {
        await using var scope = factory.CreateTenantScope(org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.ConfirmationTokens.AsNoTracking()
            .Where(t => tokens.Contains(t.Token))
            .Select(t => t.Token)
            .ToArrayAsync();
    }

    private async Task<int> RunJobAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ConfirmationTokenCleanupJob>().RunAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Borra_solo_los_tokens_caducados_o_usados_hace_mas_de_7_dias()
    {
        var day = TimeSpan.FromDays(1);
        var (org, tokens) = await CenterWithTokensAsync(
            (-8 * day, null),         // [0] caducó hace 8 días → se borra
            (-6 * day, null),         // [1] caducó hace 6 días → se queda
            (2 * day, 8 * day),       // [2] vigente, pero usado hace 8 días → se borra
            (2 * day, 6 * day),       // [3] vigente y usado hace 6 días → se queda
            (2 * day, null),          // [4] vigente y sin usar → se queda
            (-10 * day, 9 * day));    // [5] caducado y usado, los dos hace más de 7 días → se borra

        var deleted = await RunJobAsync();

        (await RemainingAsync(org, tokens)).Should().BeEquivalentTo(tokens[1], tokens[3], tokens[4]);
        deleted.Should().BeGreaterThanOrEqualTo(3, "devuelve cuántos ha borrado, de todos los centros");
    }

    [Fact]
    public async Task Limpia_todos_los_centros_a_la_vez()
    {
        var day = TimeSpan.FromDays(1);
        var (orgA, tokensA) = await CenterWithTokensAsync((-8 * day, null), (2 * day, null));
        var (orgB, tokensB) = await CenterWithTokensAsync((-9 * day, null), (2 * day, null));

        await RunJobAsync();

        (await RemainingAsync(orgA, tokensA)).Should().Equal(tokensA[1]);
        (await RemainingAsync(orgB, tokensB)).Should().Equal(tokensB[1]);
    }

    [Fact]
    public async Task Una_segunda_pasada_no_borra_nada_mas()
    {
        var day = TimeSpan.FromDays(1);
        var (org, tokens) = await CenterWithTokensAsync((-8 * day, null), (2 * day, null));
        await RunJobAsync();

        var deleted = await RunJobAsync();

        deleted.Should().Be(0);
        (await RemainingAsync(org, tokens)).Should().Equal(tokens[1]);
    }
}
