using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Persistence;
using ReservArte.IntegrationTests.Infrastructure;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Columna <c>Appointments.AttendanceConfirmedAt</c> (`1an3cktfxwm`, H-54): nula al crear la cita,
/// guarda el instante en UTC (timestamptz) y sale con «Z» en la ficha y en la agenda. Tests de
/// aceptación escritos por Claude (H-69): el implementador no los modifica.
/// </summary>
[Collection(ApiCollection.Name)]
public class AppointmentAttendanceTests(ApiFactory factory)
{
    private const string Appointments = "/api/v1/appointments";
    private static readonly DateOnly Day = new(2031, 4, 7);

    private async Task<(Guid Org, string Token, Appointment Confirmed, Appointment Plain)> SceneAsync()
    {
        var org = await factory.CreateOrganizationAsync();
        var scene = await factory.CreateAppointmentSceneAsync(org);
        var confirmed = await factory.CreateAppointmentAsync(
            org, scene.Employee, scene.Customer, Day, new TimeOnly(10, 0), new TimeOnly(10, 45), AppointmentStatuses.Confirmed);
        var plain = await factory.CreateAppointmentAsync(
            org, scene.Employee, scene.Customer, Day, new TimeOnly(12, 0), new TimeOnly(12, 45), AppointmentStatuses.Confirmed);
        var admin = await factory.CreateEmployeeAsync(org, Roles.Admin);
        return (org, await factory.TokenForAsync(org, admin.Id), confirmed, plain);
    }

    private async Task SetAttendanceAsync(Guid org, int appointmentId, DateTime value)
    {
        await using var scope = factory.CreateTenantScope(org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var appointment = await db.Appointments.SingleAsync(a => a.Id == appointmentId);
        appointment.AttendanceConfirmedAt = value;
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Una_cita_nueva_nace_sin_asistencia_confirmada()
    {
        var (org, _, _, plain) = await SceneAsync();

        await using var scope = factory.CreateTenantScope(org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Appointments.AsNoTracking().SingleAsync(a => a.Id == plain.Id))
            .AttendanceConfirmedAt.Should().BeNull();
    }

    [Fact]
    public async Task Guarda_el_instante_en_UTC_y_la_ficha_lo_devuelve_con_Z()
    {
        var (org, token, confirmed, _) = await SceneAsync();
        await SetAttendanceAsync(org, confirmed.Id, new DateTime(2031, 4, 6, 17, 45, 30, DateTimeKind.Utc));

        await using (var scope = factory.CreateTenantScope(org))
        {
            var stored = (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Appointments.AsNoTracking()
                .SingleAsync(a => a.Id == confirmed.Id)).AttendanceConfirmedAt;
            stored.Should().Be(new DateTime(2031, 4, 6, 17, 45, 30, DateTimeKind.Utc));
            stored!.Value.Kind.Should().Be(DateTimeKind.Utc);
        }

        var detail = await factory.SendAsync(HttpMethod.Get, $"{Appointments}/{confirmed.Id}", org, token);

        detail.Status.Should().Be(HttpStatusCode.OK);
        detail.ShouldBeEnvelope(success: true);
        detail.Data.GetProperty("attendanceConfirmedAt").GetString().Should().Be("2031-04-06T17:45:30Z");
    }

    [Fact]
    public async Task La_agenda_distingue_las_citas_confirmadas_por_la_clienta()
    {
        var (org, token, confirmed, plain) = await SceneAsync();
        await SetAttendanceAsync(org, confirmed.Id, new DateTime(2031, 4, 6, 9, 0, 0, DateTimeKind.Utc));

        var list = await factory.SendAsync(
            HttpMethod.Get, $"{Appointments}?from={Day:yyyy-MM-dd}&to={Day:yyyy-MM-dd}", org, token);

        list.Status.Should().Be(HttpStatusCode.OK);
        var items = list.Data.GetProperty("items").EnumerateArray().ToArray();
        items.Single(i => i.GetProperty("id").GetInt32() == confirmed.Id)
            .GetProperty("attendanceConfirmedAt").GetString().Should().Be("2031-04-06T09:00:00Z");
        items.Single(i => i.GetProperty("id").GetInt32() == plain.Id)
            .GetProperty("attendanceConfirmedAt").ValueKind.Should().Be(JsonValueKind.Null);
    }
}
