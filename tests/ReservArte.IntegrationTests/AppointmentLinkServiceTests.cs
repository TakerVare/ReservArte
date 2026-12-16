using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReservArte.Application.Common;
using ReservArte.Application.DTOs.Appointments;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Persistence;
using ReservArte.Infrastructure.Services;
using ReservArte.IntegrationTests.Infrastructure;
using ReservArte.Shared.Api;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Servicio de los enlaces del recordatorio (`1an3cktfxwp`, H-54): ver un enlace no cambia nada;
/// ejecutarlo cancela la cita como la clienta o sella su asistencia, y gasta el token. Un token
/// inexistente, caducado, usado, de otro centro o de una cita que ya no está confirmada da
/// <c>APT_LINK_INVALID</c>, siempre con el mismo mensaje. Tests de aceptación escritos por Claude
/// (H-69): el implementador no los modifica.
/// </summary>
[Collection(ApiCollection.Name)]
public class AppointmentLinkServiceTests(ApiFactory factory)
{
    private sealed record Scene(Guid Org, string OrgName, AppointmentScene Data, Appointment Appointment, string Confirm, string Cancel);

    /// <summary>
    /// Centro nuevo con una cita confirmada (cejas y tinte, en ese orden) y sus dos tokens vigentes,
    /// guardados como los guarda el envío: el hash en la base y el texto en claro para el enlace.
    /// </summary>
    private async Task<Scene> SceneAsync(string status = AppointmentStatuses.Confirmed, DateTime? expiresAt = null)
    {
        var org = await factory.CreateOrganizationAsync();
        var data = await factory.CreateAppointmentSceneAsync(org);
        var appointment = await factory.CreateAppointmentAsync(
            org, data.Employee, data.Customer, AppointmentScene.Day, new TimeOnly(10, 0), new TimeOnly(11, 15), status);

        await using var scope = factory.CreateTenantScope(org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.AppointmentServiceItems.AddRange(
            new AppointmentServiceItem
            {
                OrganizationId = org,
                AppointmentId = appointment.Id,
                ServiceId = data.Tint.Id,
                Price = 20m,
                DurationMinutes = 30,
                Order = 2,
            },
            new AppointmentServiceItem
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
        foreach (var token in new[] { confirm.Entity, cancel.Entity })
        {
            token.OrganizationId = org;
            if (expiresAt is not null)
            {
                token.ExpiresAt = expiresAt.Value;
            }
        }

        db.ConfirmationTokens.AddRange(confirm.Entity, cancel.Entity);
        await db.SaveChangesAsync();
        var orgName = await db.Organizations.Where(o => o.Id == org).Select(o => o.Name).SingleAsync();
        return new Scene(org, orgName, data, appointment, confirm.PlainToken, cancel.PlainToken);
    }

    private async Task<T> WithServiceAsync<T>(Guid org, Func<IAppointmentLinkService, Task<T>> action)
    {
        await using var scope = factory.CreateTenantScope(org);
        return await action(scope.ServiceProvider.GetRequiredService<IAppointmentLinkService>());
    }

    private async Task<Appointment> AppointmentAsync(Scene scene)
    {
        await using var scope = factory.CreateTenantScope(scene.Org);
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Appointments.AsNoTracking()
            .SingleAsync(a => a.Id == scene.Appointment.Id);
    }

    private async Task<ConfirmationToken> TokenAsync(Scene scene, string plain)
    {
        var hash = ConfirmationTokenFactory.Hash(plain);
        await using var scope = factory.CreateTenantScope(scene.Org);
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().ConfirmationTokens.AsNoTracking()
            .SingleAsync(t => t.Token == hash);
    }

    private static string ShouldBeInvalid<T>(Result<T> result)
    {
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.AptLinkInvalid);
        result.ErrorMessage.Should().NotBeNullOrWhiteSpace();
        return result.ErrorMessage!;
    }

    [Fact]
    public async Task Ver_un_enlace_devuelve_los_datos_de_la_cita_y_no_cambia_nada()
    {
        var scene = await SceneAsync();

        var result = await WithServiceAsync(scene.Org, s => s.GetAsync(scene.Cancel));

        result.Success.Should().BeTrue();
        result.Data.Should().Be(new AppointmentLinkDto(
            ConfirmationTokenActions.Cancel,
            AppointmentScene.Day,
            new TimeOnly(10, 0),
            $"{scene.Data.Brows.Name}, {scene.Data.Tint.Name}",
            $"{scene.Data.Employee.FirstName} {scene.Data.Employee.LastName}".Trim(),
            scene.OrgName));
        (await AppointmentAsync(scene)).Status.Should().Be(AppointmentStatuses.Confirmed);
        (await TokenAsync(scene, scene.Cancel)).UsedAt.Should().BeNull("los antivirus del correo abren los enlaces");
    }

    [Fact]
    public async Task Cancelar_desde_el_enlace_cancela_como_la_clienta_y_gasta_el_token()
    {
        var scene = await SceneAsync();
        var before = DateTime.UtcNow.AddSeconds(-5);

        var result = await WithServiceAsync(scene.Org, s => s.ExecuteAsync(scene.Cancel));

        result.Success.Should().BeTrue();
        result.Data!.Action.Should().Be(ConfirmationTokenActions.Cancel);
        var appointment = await AppointmentAsync(scene);
        appointment.Status.Should().Be(AppointmentStatuses.CancelledByCustomer);
        appointment.CancelledByType.Should().Be(AppointmentCancelledByTypes.Customer);
        appointment.CancelledById.Should().Be(scene.Data.Customer.Id);
        appointment.CancelledAt.Should().NotBeNull().And.BeOnOrAfter(before);
        appointment.AttendanceConfirmedAt.Should().BeNull();
        (await TokenAsync(scene, scene.Cancel)).UsedAt.Should().NotBeNull().And.BeOnOrAfter(before);
        (await TokenAsync(scene, scene.Confirm)).UsedAt.Should().BeNull();
    }

    [Fact]
    public async Task Confirmar_desde_el_enlace_sella_la_asistencia_sin_cambiar_el_estado()
    {
        var scene = await SceneAsync();
        var before = DateTime.UtcNow.AddSeconds(-5);

        var result = await WithServiceAsync(scene.Org, s => s.ExecuteAsync(scene.Confirm));

        result.Success.Should().BeTrue();
        result.Data!.Action.Should().Be(ConfirmationTokenActions.Confirm);
        var appointment = await AppointmentAsync(scene);
        appointment.Status.Should().Be(AppointmentStatuses.Confirmed);
        appointment.AttendanceConfirmedAt.Should().NotBeNull().And.BeOnOrAfter(before);
        appointment.CancelledAt.Should().BeNull();
        (await TokenAsync(scene, scene.Confirm)).UsedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task Un_enlace_usado_ya_no_vale_ni_para_verlo()
    {
        var scene = await SceneAsync();
        await WithServiceAsync(scene.Org, s => s.ExecuteAsync(scene.Confirm));

        ShouldBeInvalid(await WithServiceAsync(scene.Org, s => s.ExecuteAsync(scene.Confirm)));
        ShouldBeInvalid(await WithServiceAsync(scene.Org, s => s.GetAsync(scene.Confirm)));
    }

    [Fact]
    public async Task Tras_cancelar_el_enlace_de_confirmar_deja_de_valer()
    {
        var scene = await SceneAsync();
        await WithServiceAsync(scene.Org, s => s.ExecuteAsync(scene.Cancel));

        ShouldBeInvalid(await WithServiceAsync(scene.Org, s => s.ExecuteAsync(scene.Confirm)));
        (await AppointmentAsync(scene)).AttendanceConfirmedAt.Should().BeNull();
    }

    [Fact]
    public async Task Un_enlace_caducado_no_vale_y_no_toca_la_cita()
    {
        var scene = await SceneAsync(expiresAt: DateTime.UtcNow.AddMinutes(-1));

        ShouldBeInvalid(await WithServiceAsync(scene.Org, s => s.GetAsync(scene.Cancel)));
        ShouldBeInvalid(await WithServiceAsync(scene.Org, s => s.ExecuteAsync(scene.Cancel)));
        (await AppointmentAsync(scene)).Status.Should().Be(AppointmentStatuses.Confirmed);
        (await TokenAsync(scene, scene.Cancel)).UsedAt.Should().BeNull();
    }

    [Theory]
    [InlineData(AppointmentStatuses.Pending)]
    [InlineData(AppointmentStatuses.Completed)]
    [InlineData(AppointmentStatuses.CancelledByBusiness)]
    public async Task El_enlace_de_una_cita_que_no_esta_confirmada_no_vale(string status)
    {
        var scene = await SceneAsync(status);

        ShouldBeInvalid(await WithServiceAsync(scene.Org, s => s.GetAsync(scene.Confirm)));
        ShouldBeInvalid(await WithServiceAsync(scene.Org, s => s.ExecuteAsync(scene.Cancel)));
        (await AppointmentAsync(scene)).Status.Should().Be(status);
    }

    [Fact]
    public async Task El_enlace_de_otro_centro_no_vale_y_no_toca_su_cita()
    {
        var a = await SceneAsync();
        var b = await SceneAsync();

        ShouldBeInvalid(await WithServiceAsync(b.Org, s => s.GetAsync(a.Cancel)));
        ShouldBeInvalid(await WithServiceAsync(b.Org, s => s.ExecuteAsync(a.Cancel)));
        (await AppointmentAsync(a)).Status.Should().Be(AppointmentStatuses.Confirmed);
    }

    [Fact]
    public async Task El_hash_guardado_no_sirve_como_enlace()
    {
        var scene = await SceneAsync();
        var stored = ConfirmationTokenFactory.Hash(scene.Cancel);

        ShouldBeInvalid(await WithServiceAsync(scene.Org, s => s.ExecuteAsync(stored)));
        (await AppointmentAsync(scene)).Status.Should().Be(AppointmentStatuses.Confirmed);
    }

    [Fact]
    public async Task Todos_los_rechazos_dan_el_mismo_mensaje()
    {
        var used = await SceneAsync();
        await WithServiceAsync(used.Org, s => s.ExecuteAsync(used.Confirm));
        var expired = await SceneAsync(expiresAt: DateTime.UtcNow.AddMinutes(-1));
        var pending = await SceneAsync(AppointmentStatuses.Pending);

        var messages = new[]
        {
            ShouldBeInvalid(await WithServiceAsync(used.Org, s => s.GetAsync("no-existe"))),
            ShouldBeInvalid(await WithServiceAsync(used.Org, s => s.GetAsync(used.Confirm))),
            ShouldBeInvalid(await WithServiceAsync(expired.Org, s => s.GetAsync(expired.Confirm))),
            ShouldBeInvalid(await WithServiceAsync(pending.Org, s => s.GetAsync(pending.Confirm))),
            ShouldBeInvalid(await WithServiceAsync(used.Org, s => s.ExecuteAsync("no-existe"))),
            ShouldBeInvalid(await WithServiceAsync(used.Org, s => s.ExecuteAsync(used.Confirm))),
            ShouldBeInvalid(await WithServiceAsync(expired.Org, s => s.ExecuteAsync(expired.Confirm))),
            ShouldBeInvalid(await WithServiceAsync(pending.Org, s => s.ExecuteAsync(pending.Confirm))),
        };

        messages.Distinct().Should().ContainSingle("el mensaje no debe revelar por qué no vale el enlace");
    }
}
