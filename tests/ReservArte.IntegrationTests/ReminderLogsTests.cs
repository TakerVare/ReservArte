using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Persistence;
using ReservArte.IntegrationTests.Infrastructure;
using ReservArte.Shared.Api;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Historial de avisos del centro (`1an3cktg5xb`): <c>GET /api/v1/reminders/logs</c>, paginado y
/// filtrado por estado, canal y rango de <c>createdAt</c>. Solo Admin y Manager. La hora de la cita
/// sale en UTC, convertida desde la hora local del centro (un centro sin configuración usa
/// Europe/Madrid). Tests de aceptación escritos por Claude (H-69): el implementador no los modifica.
/// </summary>
[Collection(ApiCollection.Name)]
public class ReminderLogsTests(ApiFactory factory)
{
    private const string Logs = "/api/v1/reminders/logs";

    private static readonly DateTime T0 = new(2031, 1, 10, 8, 0, 0, DateTimeKind.Utc);

    private sealed record Center(Guid Org, string Token, string CustomerName, int WinterAppointmentId, int SummerAppointmentId, int[] LogIds);

    private async Task<string> StaffTokenAsync(Guid organizationId, string rol)
    {
        var caller = await factory.CreateEmployeeAsync(organizationId, rol);
        return await factory.TokenForAsync(organizationId, caller.Id);
    }

    /// <summary>
    /// Centro nuevo (sin configuración: Europe/Madrid) con una cita en invierno (14-ene-2031 a las 10:00,
    /// UTC+1) y otra en verano (14-jul-2031 a las 10:00, UTC+2), y cuatro avisos:
    /// [0] invierno, email, sent, T0;
    /// [1] invierno, whatsapp, failed («Número no válido»), T0 + 2 h;
    /// [2] verano, email, pending, T0 + 1 h;
    /// [3] verano, whatsapp, sent, T0 + 3 h.
    /// Del más reciente al más antiguo: [3], [1], [2], [0].
    /// </summary>
    private async Task<Center> CenterAsync()
    {
        var org = await factory.CreateOrganizationAsync();
        var scene = await factory.CreateAppointmentSceneAsync(org);
        var winter = await factory.CreateAppointmentAsync(
            org, scene.Employee, scene.Customer, new DateOnly(2031, 1, 14), new TimeOnly(10, 0), new TimeOnly(10, 45),
            AppointmentStatuses.Confirmed);
        var summer = await factory.CreateAppointmentAsync(
            org, scene.Employee, scene.Customer, new DateOnly(2031, 7, 14), new TimeOnly(10, 0), new TimeOnly(10, 45),
            AppointmentStatuses.Confirmed);

        await using var scope = factory.CreateTenantScope(org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var template = new MessageTemplate
        {
            OrganizationId = org,
            Name = "Aviso",
            Type = MessageTemplateTypes.EmailReminder,
            Subject = "Tu cita",
            Body = "Hola, {{customerName}}.",
        };
        db.MessageTemplates.Add(template);
        await db.SaveChangesAsync();
        var configuration = new ReminderConfiguration
        {
            OrganizationId = org,
            ReminderOrder = 1,
            HoursBeforeAppointment = 24,
            Channel = ReminderChannels.Both,
            MessageTemplateId = template.Id,
        };
        db.ReminderConfigurations.Add(configuration);
        await db.SaveChangesAsync();

        ReminderLog Log(int appointmentId, string channel, string status, int hours, string? error = null) => new()
        {
            OrganizationId = org,
            AppointmentId = appointmentId,
            ReminderConfigurationId = configuration.Id,
            Channel = channel,
            Status = status,
            SentAt = status == ReminderLogStatuses.Sent ? T0.AddHours(hours).AddMinutes(1) : null,
            ErrorMessage = error,
            CreatedAt = T0.AddHours(hours),
        };

        var logs = new[]
        {
            Log(winter.Id, ReminderChannels.Email, ReminderLogStatuses.Sent, 0),
            Log(winter.Id, ReminderChannels.WhatsApp, ReminderLogStatuses.Failed, 2, "Número no válido"),
            Log(summer.Id, ReminderChannels.Email, ReminderLogStatuses.Pending, 1),
            Log(summer.Id, ReminderChannels.WhatsApp, ReminderLogStatuses.Sent, 3),
        };
        db.ReminderLogs.AddRange(logs);
        await db.SaveChangesAsync();

        var customerName = $"{scene.Customer.FirstName} {scene.Customer.LastName}".Trim();
        return new Center(
            org, await StaffTokenAsync(org, Roles.Manager), customerName, winter.Id, summer.Id, logs.Select(l => l.Id).ToArray());
    }

    private Task<ApiResult> GetAsync(Center center, string query = "") =>
        factory.SendAsync(HttpMethod.Get, Logs + query, center.Org, center.Token);

    private static int[] Ids(ApiResult result) =>
        result.Data.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetInt32()).ToArray();

    private static JsonElement Pagination(ApiResult result) =>
        result.Body.GetProperty("meta").GetProperty("pagination");

    private static void ShouldBeValidationError(ApiResult result, string field, string code)
    {
        result.Status.Should().Be(HttpStatusCode.BadRequest);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.GenValidationFailed);
        var detail = result.Body.GetProperty("error").GetProperty("details").EnumerateArray().Single();
        detail.GetProperty("field").GetString().Should().Be(field);
        detail.GetProperty("code").GetString().Should().Be(code);
    }

    [Fact]
    public async Task Devuelve_los_avisos_del_centro_del_mas_reciente_al_mas_antiguo_con_sus_datos()
    {
        var center = await CenterAsync();

        var result = await GetAsync(center);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        var ids = center.LogIds;
        Ids(result).Should().Equal(ids[3], ids[1], ids[2], ids[0]);
        Pagination(result).GetProperty("totalCount").GetInt32().Should().Be(4);
        Pagination(result).GetProperty("page").GetInt32().Should().Be(1);

        var failed = result.Data.GetProperty("items")[1];
        failed.GetProperty("appointmentId").GetInt32().Should().Be(center.WinterAppointmentId);
        failed.GetProperty("customerName").GetString().Should().Be(center.CustomerName);
        failed.GetProperty("channel").GetString().Should().Be("whatsapp");
        failed.GetProperty("status").GetString().Should().Be("failed");
        failed.GetProperty("errorMessage").GetString().Should().Be("Número no válido");
        failed.GetProperty("sentAt").ValueKind.Should().Be(JsonValueKind.Null);
        failed.GetProperty("createdAt").GetString().Should().Be("2031-01-10T10:00:00Z");

        var sent = result.Data.GetProperty("items")[3];
        sent.GetProperty("sentAt").GetString().Should().Be("2031-01-10T08:01:00Z");
        sent.GetProperty("errorMessage").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task La_hora_de_la_cita_sale_en_UTC_desde_la_hora_local_del_centro()
    {
        var center = await CenterAsync();

        var items = (await GetAsync(center)).Data.GetProperty("items").EnumerateArray().ToArray();

        // 10:00 en Madrid: 09:00Z en invierno (UTC+1) y 08:00Z en verano (UTC+2).
        items.Single(i => i.GetProperty("id").GetInt32() == center.LogIds[0])
            .GetProperty("appointmentStart").GetString().Should().Be("2031-01-14T09:00:00Z");
        items.Single(i => i.GetProperty("id").GetInt32() == center.LogIds[3])
            .GetProperty("appointmentStart").GetString().Should().Be("2031-07-14T08:00:00Z");
    }

    [Fact]
    public async Task Filtra_por_estado_por_canal_y_por_rango_semiabierto_de_creacion()
    {
        var center = await CenterAsync();
        var ids = center.LogIds;

        Ids(await GetAsync(center, "?status=sent")).Should().Equal(ids[3], ids[0]);
        Ids(await GetAsync(center, "?channel=email")).Should().Equal(ids[2], ids[0]);
        Ids(await GetAsync(center, "?status=sent&channel=whatsapp")).Should().Equal(ids[3]);

        // [T0 + 1 h, T0 + 3 h): entra el de T0 + 1 h y no el de T0 + 3 h.
        var range = await GetAsync(center, "?from=2031-01-10T09:00:00Z&to=2031-01-10T11:00:00Z");
        Ids(range).Should().Equal(ids[1], ids[2]);
        Pagination(range).GetProperty("totalCount").GetInt32().Should().Be(2);

        // Con desplazamiento: 10:00+01:00 es T0 + 1 h.
        Ids(await GetAsync(center, "?from=2031-01-10T10:00:00%2B01:00")).Should().Equal(ids[3], ids[1], ids[2]);
    }

    [Fact]
    public async Task Pagina_y_devuelve_la_paginacion_en_meta()
    {
        var center = await CenterAsync();
        var ids = center.LogIds;

        var second = await GetAsync(center, "?page=2&pageSize=3");

        second.Status.Should().Be(HttpStatusCode.OK);
        Ids(second).Should().Equal(ids[0]);
        var pagination = Pagination(second);
        pagination.GetProperty("page").GetInt32().Should().Be(2);
        pagination.GetProperty("pageSize").GetInt32().Should().Be(3);
        pagination.GetProperty("totalCount").GetInt32().Should().Be(4);
        pagination.GetProperty("totalPages").GetInt32().Should().Be(2);
    }

    [Theory]
    [InlineData("?status=entregado", "status", "UnknownStatus")]
    [InlineData("?channel=sms", "channel", "UnknownChannel")]
    [InlineData("?channel=both", "channel", "UnknownChannel")]
    [InlineData("?from=2031-01-10T09:00:00", "from", "MissingTimeZone")]
    [InlineData("?to=2031-01-10T09:00:00", "to", "MissingTimeZone")]
    public async Task Un_filtro_no_valido_da_400_en_su_campo(string query, string field, string code)
    {
        var center = await CenterAsync();

        ShouldBeValidationError(await GetAsync(center, query), field, code);
    }

    [Fact]
    public async Task No_muestra_los_avisos_de_otro_centro()
    {
        var a = await CenterAsync();
        var b = await CenterAsync();

        var result = await GetAsync(b);

        Ids(result).Should().BeEquivalentTo(b.LogIds);
        Ids(result).Should().NotIntersectWith(a.LogIds);
    }

    [Theory]
    [InlineData(Roles.Employee)]
    [InlineData(Roles.Customer)]
    public async Task Un_empleado_y_una_clienta_reciben_403(string rol)
    {
        var center = await CenterAsync();
        var token = rol == Roles.Customer
            ? await factory.TokenForAsync(center.Org, (await factory.CreateCustomerAsync(center.Org)).Id)
            : await StaffTokenAsync(center.Org, rol);

        var result = await factory.SendAsync(HttpMethod.Get, Logs, center.Org, token);

        result.Status.Should().Be(HttpStatusCode.Forbidden);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.GenForbidden);
    }
}
