using System.Net;
using System.Reflection;
using AwesomeAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReservArte.API.Controllers;
using ReservArte.API.Extensions;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Persistence;
using ReservArte.Infrastructure.Services;
using ReservArte.IntegrationTests.Infrastructure;
using ReservArte.Shared.Api;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Endpoints públicos de los enlaces del recordatorio (`1an3cktfxwp`): <c>GET|POST
/// /api/v1/appointment-links/{token}</c>, sin sesión (el centro sale de la cabecera, como en el resto),
/// con envelope en todas las respuestas y con su propio límite de peticiones por IP. Tests de
/// aceptación escritos por Claude (H-69): el implementador no los modifica.
/// </summary>
[Collection(ApiCollection.Name)]
public class AppointmentLinksTests(ApiFactory factory)
{
    private const string Links = "/api/v1/appointment-links";

    private sealed record Scene(Guid Org, int AppointmentId, string Confirm, string Cancel);

    private async Task<Scene> SceneAsync()
    {
        var org = await factory.CreateOrganizationAsync();
        var data = await factory.CreateAppointmentSceneAsync(org);
        var appointment = await factory.CreateAppointmentAsync(
            org, data.Employee, data.Customer, AppointmentScene.Day, new TimeOnly(10, 0), new TimeOnly(10, 45),
            AppointmentStatuses.Confirmed);

        await using var scope = factory.CreateTenantScope(org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.AppointmentServiceItems.Add(new AppointmentServiceItem
        {
            OrganizationId = org,
            AppointmentId = appointment.Id,
            ServiceId = data.Brows.Id,
            Price = 25m,
            DurationMinutes = 45,
            Order = 1,
        });
        var now = DateTime.UtcNow;
        var confirm = ConfirmationTokenFactory.Create(appointment.Id, ConfirmationTokenActions.Confirm, now);
        var cancel = ConfirmationTokenFactory.Create(appointment.Id, ConfirmationTokenActions.Cancel, now);
        confirm.Entity.OrganizationId = org;
        cancel.Entity.OrganizationId = org;
        db.ConfirmationTokens.AddRange(confirm.Entity, cancel.Entity);
        await db.SaveChangesAsync();
        return new Scene(org, appointment.Id, confirm.PlainToken, cancel.PlainToken);
    }

    private async Task<string> StatusAsync(Scene scene)
    {
        await using var scope = factory.CreateTenantScope(scene.Org);
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Appointments.AsNoTracking()
            .Where(a => a.Id == scene.AppointmentId).Select(a => a.Status).SingleAsync();
    }

    [Fact]
    public async Task GET_sin_sesion_devuelve_el_resumen_de_la_cita_y_no_cambia_nada()
    {
        var scene = await SceneAsync();

        var result = await factory.SendAsync(HttpMethod.Get, $"{Links}/{scene.Cancel}", scene.Org, token: null);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Data.GetProperty("action").GetString().Should().Be("cancel");
        result.Data.GetProperty("appointmentDate").GetString().Should().Be("2031-03-03");
        result.Data.GetProperty("startTime").GetString().Should().Be("10:00:00");
        result.Data.GetProperty("serviceName").GetString().Should().NotBeNullOrEmpty();
        result.Data.GetProperty("employeeName").GetString().Should().NotBeNullOrEmpty();
        result.Data.GetProperty("organizationName").GetString().Should().NotBeNullOrEmpty();
        (await StatusAsync(scene)).Should().Be(AppointmentStatuses.Confirmed);
    }

    [Fact]
    public async Task POST_sin_sesion_cancela_la_cita()
    {
        var scene = await SceneAsync();

        var result = await factory.SendAsync(HttpMethod.Post, $"{Links}/{scene.Cancel}", scene.Org, token: null);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Data.GetProperty("action").GetString().Should().Be("cancel");
        (await StatusAsync(scene)).Should().Be(AppointmentStatuses.CancelledByCustomer);
    }

    [Fact]
    public async Task POST_sin_sesion_confirma_la_asistencia()
    {
        var scene = await SceneAsync();

        var result = await factory.SendAsync(HttpMethod.Post, $"{Links}/{scene.Confirm}", scene.Org, token: null);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Data.GetProperty("action").GetString().Should().Be("confirm");
        await using var scope = factory.CreateTenantScope(scene.Org);
        (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Appointments.AsNoTracking()
            .SingleAsync(a => a.Id == scene.AppointmentId)).AttendanceConfirmedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task Un_segundo_POST_da_400_APT_LINK_INVALID()
    {
        var scene = await SceneAsync();
        await factory.SendAsync(HttpMethod.Post, $"{Links}/{scene.Confirm}", scene.Org, token: null);

        var again = await factory.SendAsync(HttpMethod.Post, $"{Links}/{scene.Confirm}", scene.Org, token: null);

        again.Status.Should().Be(HttpStatusCode.BadRequest);
        again.ShouldBeEnvelope(success: false);
        again.ErrorCode.Should().Be(ErrorCodes.AptLinkInvalid);
    }

    [Fact]
    public async Task Un_token_desconocido_o_de_otro_centro_da_400_APT_LINK_INVALID()
    {
        var a = await SceneAsync();
        var b = await SceneAsync();

        var unknown = await factory.SendAsync(HttpMethod.Get, $"{Links}/no-existe", a.Org, token: null);
        var foreign = await factory.SendAsync(HttpMethod.Post, $"{Links}/{a.Cancel}", b.Org, token: null);

        foreach (var result in new[] { unknown, foreign })
        {
            result.Status.Should().Be(HttpStatusCode.BadRequest);
            result.ShouldBeEnvelope(success: false);
            result.ErrorCode.Should().Be(ErrorCodes.AptLinkInvalid);
        }

        (await StatusAsync(a)).Should().Be(AppointmentStatuses.Confirmed);
    }

    [Fact]
    public void El_controlador_es_publico_y_lleva_su_propio_limite_de_peticiones()
    {
        var controller = typeof(AppointmentLinksController);

        controller.GetCustomAttribute<AuthorizeAttribute>().Should().BeNull();
        controller.GetCustomAttribute<RouteAttribute>()!.Template.Should().Be("api/v1/appointment-links");
        controller.GetCustomAttribute<EnableRateLimitingAttribute>()!.PolicyName
            .Should().Be(RateLimitingServiceExtensions.AppointmentLinksPolicy);
        RateLimitingServiceExtensions.AppointmentLinksPolicy.Should().Be("appointment-links");
        controller.GetMethods().SelectMany(m => m.GetCustomAttributes<AuthorizeAttribute>()).Should().BeEmpty();
    }
}
