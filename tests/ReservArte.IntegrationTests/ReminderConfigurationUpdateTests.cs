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
/// Edición de un recordatorio del centro (`1an3cktg5xa`): <c>PUT /api/v1/reminders/configuration/{id}</c>.
/// Solo Admin y Manager; cambia antelación, canal, si está activo y franja, y nada más; 404 si no es
/// del centro. Tests de aceptación escritos por Claude (H-69): el implementador no los modifica.
/// </summary>
[Collection(ApiCollection.Name)]
public class ReminderConfigurationUpdateTests(ApiFactory factory)
{
    private const string Configuration = "/api/v1/reminders/configuration";

    private async Task<string> StaffTokenAsync(Guid organizationId, string rol)
    {
        var caller = await factory.CreateEmployeeAsync(organizationId, rol);
        return await factory.TokenForAsync(organizationId, caller.Id);
    }

    /// <summary>Centro nuevo con un recordatorio de 24 h por email, sin franja, orden 1.</summary>
    private async Task<(Guid Org, int ReminderId, int TemplateId)> CenterAsync()
    {
        var org = await factory.CreateOrganizationAsync();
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
        var reminder = new ReminderConfiguration
        {
            OrganizationId = org,
            ReminderOrder = 1,
            HoursBeforeAppointment = 24,
            Channel = ReminderChannels.Email,
            MessageTemplateId = template.Id,
        };
        db.ReminderConfigurations.Add(reminder);
        await db.SaveChangesAsync();
        return (org, reminder.Id, template.Id);
    }

    private async Task<ReminderConfiguration> RowAsync(Guid org, int id)
    {
        await using var scope = factory.CreateTenantScope(org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.ReminderConfigurations.AsNoTracking().SingleAsync(r => r.Id == id);
    }

    private Task<ApiResult> Put(Guid org, string? token, int id, object body) =>
        factory.SendAsync(HttpMethod.Put, $"{Configuration}/{id}", org, token, body);

    private static object Body(
        int hours = 48, string channel = "both", bool isActive = true, string? start = "09:00:00", string? end = "20:00:00") =>
        new
        {
            hoursBeforeAppointment = hours,
            channel,
            isActive,
            allowedSendStartTime = start,
            allowedSendEndTime = end,
        };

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
    public async Task Un_manager_cambia_la_antelacion_el_canal_y_la_franja()
    {
        var (org, id, templateId) = await CenterAsync();

        var result = await Put(org, await StaffTokenAsync(org, Roles.Manager), id, Body());

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Data.GetProperty("id").GetInt32().Should().Be(id);
        result.Data.GetProperty("hoursBeforeAppointment").GetInt32().Should().Be(48);
        result.Data.GetProperty("channel").GetString().Should().Be("both");
        result.Data.GetProperty("isActive").GetBoolean().Should().BeTrue();
        result.Data.GetProperty("allowedSendStartTime").GetString().Should().Be("09:00:00");
        result.Data.GetProperty("allowedSendEndTime").GetString().Should().Be("20:00:00");
        result.Data.GetProperty("reminderOrder").GetInt32().Should().Be(1);
        result.Data.GetProperty("messageTemplateId").GetInt32().Should().Be(templateId);
        result.Data.GetProperty("messageTemplateName").GetString().Should().Be("Aviso");

        var row = await RowAsync(org, id);
        row.Should().BeEquivalentTo(new
        {
            HoursBeforeAppointment = 48,
            Channel = "both",
            IsActive = true,
            AllowedSendStartTime = (TimeOnly?)new TimeOnly(9, 0),
            AllowedSendEndTime = (TimeOnly?)new TimeOnly(20, 0),
            ReminderOrder = 1,
            MessageTemplateId = templateId,
        });
        row.UpdatedAt.Should().NotBeNull("editar sella la fecha de actualización");
    }

    [Fact]
    public async Task Un_admin_lo_desactiva_y_quita_la_franja()
    {
        var (org, id, _) = await CenterAsync();
        var token = await StaffTokenAsync(org, Roles.Admin);
        (await Put(org, token, id, Body())).Status.Should().Be(HttpStatusCode.OK);

        var result = await Put(org, token, id, Body(hours: 2, channel: "whatsapp", isActive: false, start: null, end: null));

        result.Status.Should().Be(HttpStatusCode.OK);
        result.Data.GetProperty("isActive").GetBoolean().Should().BeFalse();
        result.Data.GetProperty("allowedSendStartTime").ValueKind.Should().Be(JsonValueKind.Null);
        result.Data.GetProperty("allowedSendEndTime").ValueKind.Should().Be(JsonValueKind.Null);
        var row = await RowAsync(org, id);
        row.IsActive.Should().BeFalse();
        row.Channel.Should().Be("whatsapp");
        row.HoursBeforeAppointment.Should().Be(2);
        row.AllowedSendStartTime.Should().BeNull();
        row.AllowedSendEndTime.Should().BeNull();
    }

    [Fact]
    public async Task Una_franja_con_una_sola_hora_da_400_y_no_cambia_nada()
    {
        var (org, id, _) = await CenterAsync();

        var result = await Put(org, await StaffTokenAsync(org, Roles.Admin), id, Body(start: "09:00:00", end: null));

        ShouldBeValidationError(result, "allowedSendStartTime", "InvalidTimeRange");
        var row = await RowAsync(org, id);
        row.HoursBeforeAppointment.Should().Be(24);
        row.Channel.Should().Be("email");
        row.UpdatedAt.Should().BeNull();
    }

    [Fact]
    public async Task Una_antelacion_fuera_de_rango_da_400()
    {
        var (org, id, _) = await CenterAsync();

        ShouldBeValidationError(
            await Put(org, await StaffTokenAsync(org, Roles.Admin), id, Body(hours: 169)),
            "hoursBeforeAppointment", "HoursOutOfRange");
    }

    [Fact]
    public async Task Un_canal_fuera_del_catalogo_da_400()
    {
        var (org, id, _) = await CenterAsync();

        ShouldBeValidationError(
            await Put(org, await StaffTokenAsync(org, Roles.Admin), id, Body(channel: "sms")),
            "channel", "ChannelNotInCatalog");
    }

    [Fact]
    public async Task El_recordatorio_de_otro_centro_da_404_y_no_se_toca()
    {
        var (orgA, idA, _) = await CenterAsync();
        var (orgB, _, _) = await CenterAsync();

        var result = await Put(orgB, await StaffTokenAsync(orgB, Roles.Admin), idA, Body());

        result.Status.Should().Be(HttpStatusCode.NotFound);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.GenNotFound);
        var row = await RowAsync(orgA, idA);
        row.HoursBeforeAppointment.Should().Be(24);
        row.UpdatedAt.Should().BeNull();
    }

    [Fact]
    public async Task Un_recordatorio_inexistente_da_404()
    {
        var (org, _, _) = await CenterAsync();

        var result = await Put(org, await StaffTokenAsync(org, Roles.Admin), int.MaxValue, Body());

        result.Status.Should().Be(HttpStatusCode.NotFound);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.GenNotFound);
    }

    [Theory]
    [InlineData(Roles.Employee)]
    [InlineData(Roles.Customer)]
    public async Task Un_empleado_y_una_clienta_reciben_403_al_editar(string rol)
    {
        var (org, id, _) = await CenterAsync();
        var token = rol == Roles.Customer
            ? await factory.TokenForAsync(org, (await factory.CreateCustomerAsync(org)).Id)
            : await StaffTokenAsync(org, rol);

        var result = await Put(org, token, id, Body());

        result.Status.Should().Be(HttpStatusCode.Forbidden);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.GenForbidden);
        (await RowAsync(org, id)).UpdatedAt.Should().BeNull();
    }
}
