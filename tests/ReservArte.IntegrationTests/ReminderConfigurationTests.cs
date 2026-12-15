using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Persistence;
using ReservArte.IntegrationTests.Infrastructure;
using ReservArte.Shared.Api;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Lectura de los recordatorios del centro (`1an3cktg5x9`): <c>GET /api/v1/reminders/configuration</c>.
/// Solo Admin y Manager; activos e inactivos, por orden, con el nombre de su plantilla; cada centro
/// ve solo los suyos. Tests de aceptación escritos por Claude (H-69): el implementador no los modifica.
/// </summary>
[Collection(ApiCollection.Name)]
public class ReminderConfigurationTests(ApiFactory factory)
{
    private const string Configuration = "/api/v1/reminders/configuration";

    private async Task<string> StaffTokenAsync(Guid organizationId, string rol)
    {
        var caller = await factory.CreateEmployeeAsync(organizationId, rol);
        return await factory.TokenForAsync(organizationId, caller.Id);
    }

    /// <summary>
    /// Centro nuevo con tres recordatorios: 48 h por email (orden 1), 2 h por los dos canales entre
    /// las 09:00 y las 20:30 (orden 2) y uno inactivo de 1 h por WhatsApp (orden 3). Se dan de alta
    /// en desorden para que el orden de la respuesta salga de la consulta, no del alta ni del id.
    /// </summary>
    private async Task<(Guid Org, int[] Ids)> CenterWithRemindersAsync()
    {
        var org = await factory.CreateOrganizationAsync();
        await using var scope = factory.CreateTenantScope(org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var email = new MessageTemplate
        {
            OrganizationId = org,
            Name = "Aviso por email",
            Type = MessageTemplateTypes.EmailReminder,
            Subject = "Tu cita",
            Body = "Hola, {{customerName}}.",
        };
        var whatsapp = new MessageTemplate
        {
            OrganizationId = org,
            Name = "Aviso por WhatsApp",
            Type = MessageTemplateTypes.WhatsAppReminder,
            Body = "Hola, {{customerName}}.",
        };
        db.MessageTemplates.AddRange(email, whatsapp);
        await db.SaveChangesAsync();

        var inactive = new ReminderConfiguration
        {
            OrganizationId = org,
            ReminderOrder = 3,
            HoursBeforeAppointment = 1,
            Channel = ReminderChannels.WhatsApp,
            IsActive = false,
            MessageTemplateId = whatsapp.Id,
        };
        var sameDay = new ReminderConfiguration
        {
            OrganizationId = org,
            ReminderOrder = 2,
            HoursBeforeAppointment = 2,
            Channel = ReminderChannels.Both,
            AllowedSendStartTime = new TimeOnly(9, 0),
            AllowedSendEndTime = new TimeOnly(20, 30),
            MessageTemplateId = whatsapp.Id,
        };
        var dayBefore = new ReminderConfiguration
        {
            OrganizationId = org,
            ReminderOrder = 1,
            HoursBeforeAppointment = 48,
            Channel = ReminderChannels.Email,
            MessageTemplateId = email.Id,
        };
        // Uno a uno y en este orden: los ids quedan 2.º, 1.º y 3.º del orden esperado, que no coincide
        // ni con el orden de alta ni con el de id (ascendente o descendente).
        foreach (var configuration in new[] { sameDay, dayBefore, inactive })
        {
            db.ReminderConfigurations.Add(configuration);
            await db.SaveChangesAsync();
        }

        return (org, [dayBefore.Id, sameDay.Id, inactive.Id]);
    }

    private static JsonElement[] Items(ApiResult result) =>
        result.Data.GetProperty("items").EnumerateArray().ToArray();

    [Fact]
    public async Task El_centro_piloto_ve_su_recordatorio_de_24_horas_por_email()
    {
        var result = await factory.SendAsync(
            HttpMethod.Get, Configuration, TestData.OrgA, await StaffTokenAsync(TestData.OrgA, Roles.Admin));

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        var pilot = Items(result).Should().ContainSingle(i => i.GetProperty("reminderOrder").GetInt32() == 1).Subject;
        pilot.GetProperty("hoursBeforeAppointment").GetInt32().Should().Be(24);
        pilot.GetProperty("channel").GetString().Should().Be("email");
        pilot.GetProperty("isActive").GetBoolean().Should().BeTrue();
        pilot.GetProperty("allowedSendStartTime").GetString().Should().Be("09:00:00");
        pilot.GetProperty("allowedSendEndTime").GetString().Should().Be("21:00:00");
        pilot.GetProperty("messageTemplateName").GetString().Should().Be("Recordatorio de cita");
    }

    [Fact]
    public async Task Devuelve_activos_e_inactivos_por_orden_con_todos_sus_campos()
    {
        var (org, ids) = await CenterWithRemindersAsync();

        var result = await factory.SendAsync(HttpMethod.Get, Configuration, org, await StaffTokenAsync(org, Roles.Manager));

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        var items = Items(result);
        items.Select(i => i.GetProperty("id").GetInt32()).Should().Equal(ids);
        items.Select(i => i.GetProperty("reminderOrder").GetInt32()).Should().Equal(1, 2, 3);
        items.Select(i => i.GetProperty("isActive").GetBoolean()).Should().Equal(true, true, false);
        items.Select(i => i.GetProperty("messageTemplateName").GetString())
            .Should().Equal("Aviso por email", "Aviso por WhatsApp", "Aviso por WhatsApp");

        var sameDay = items[1];
        sameDay.GetProperty("hoursBeforeAppointment").GetInt32().Should().Be(2);
        sameDay.GetProperty("channel").GetString().Should().Be("both");
        sameDay.GetProperty("allowedSendStartTime").GetString().Should().Be("09:00:00");
        sameDay.GetProperty("allowedSendEndTime").GetString().Should().Be("20:30:00");
        sameDay.GetProperty("messageTemplateId").GetInt32().Should().BePositive();

        items[0].GetProperty("allowedSendStartTime").ValueKind.Should().Be(JsonValueKind.Null);
        items[0].GetProperty("allowedSendEndTime").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Un_centro_sin_recordatorios_recibe_la_lista_vacia()
    {
        var org = await factory.CreateOrganizationAsync();

        var result = await factory.SendAsync(HttpMethod.Get, Configuration, org, await StaffTokenAsync(org, Roles.Admin));

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        Items(result).Should().BeEmpty();
    }

    [Theory]
    [InlineData(Roles.Employee)]
    [InlineData(Roles.Customer)]
    public async Task Un_empleado_y_una_clienta_reciben_403(string rol)
    {
        var (org, _) = await CenterWithRemindersAsync();
        var token = rol == Roles.Customer
            ? await factory.TokenForAsync(org, (await factory.CreateCustomerAsync(org)).Id)
            : await StaffTokenAsync(org, rol);

        var result = await factory.SendAsync(HttpMethod.Get, Configuration, org, token);

        result.Status.Should().Be(HttpStatusCode.Forbidden);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.GenForbidden);
    }

    [Fact]
    public async Task Sin_sesion_da_401()
    {
        var (org, _) = await CenterWithRemindersAsync();

        var result = await factory.SendAsync(HttpMethod.Get, Configuration, org, token: null);

        result.Status.Should().Be(HttpStatusCode.Unauthorized);
        result.ShouldBeEnvelope(success: false);
    }

    [Fact]
    public async Task Un_centro_no_ve_los_recordatorios_de_otro()
    {
        var (orgA, idsA) = await CenterWithRemindersAsync();
        var (orgB, idsB) = await CenterWithRemindersAsync();

        var resultB = await factory.SendAsync(HttpMethod.Get, Configuration, orgB, await StaffTokenAsync(orgB, Roles.Admin));

        var seen = Items(resultB).Select(i => i.GetProperty("id").GetInt32()).ToArray();
        seen.Should().Equal(idsB);
        seen.Should().NotIntersectWith(idsA);
    }
}
