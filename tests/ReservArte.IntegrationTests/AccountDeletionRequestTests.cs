using System.Globalization;
using System.Net;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Persistence;
using ReservArte.IntegrationTests.Infrastructure;
using ReservArte.Shared.Api;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Solicitud de supresión de datos (1an3ckthc96, H-71): <c>POST /api/v1/account/deletion-request</c>.
/// Durante el piloto el centro la recibe por email y la tramita a mano: la API no borra ni da de
/// baja nada, y el correo no lleva datos de salud ni notas.
/// </summary>
[Collection(ApiCollection.Name)]
public class AccountDeletionRequestTests(ApiFactory factory)
{
    private const string DeletionRequest = "/api/v1/account/deletion-request";
    private const string Subject = "Solicitud de supresión de datos";

    private Task<ApiResult> Request(Guid org, string? token) =>
        factory.SendAsync(HttpMethod.Post, DeletionRequest, org, token);

    private async Task<string> OrganizationEmailAsync(Guid org)
    {
        await using var scope = factory.CreateTenantScope(org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await db.Organizations.AsNoTracking().SingleAsync(o => o.Id == org)).Email;
    }

    private EmailMessage[] SentTo(string to) =>
        factory.Emails.Sent.Where(m => m.To == to).ToArray();

    [Fact]
    public async Task Sin_token_da_401()
    {
        var result = await Request(TestData.OrgA, null);

        result.Status.Should().Be(HttpStatusCode.Unauthorized);
        result.ShouldBeEnvelope(success: false);
    }

    [Fact]
    public async Task La_clienta_la_pide_y_el_centro_recibe_un_email_con_sus_datos_de_cuenta()
    {
        var org = await factory.CreateOrganizationAsync();
        var customer = await factory.CreateCustomerAsync(org);
        var token = await factory.TokenForAsync(org, customer.Id);
        var centerEmail = await OrganizationEmailAsync(org);
        var before = DateTime.UtcNow.AddSeconds(-5);

        var result = await Request(org, token);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        var requestedAt = result.Data.GetProperty("requestedAt").GetString()!;
        requestedAt.Should().EndWith("Z");
        DateTime.Parse(requestedAt, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal)
            .Should().BeOnOrAfter(before).And.BeOnOrBefore(DateTime.UtcNow.AddSeconds(5));

        var mail = SentTo(centerEmail).Should().ContainSingle().Subject;
        mail.Subject.Should().Be(Subject);
        mail.Body.Should().Contain(customer.FirstName)
            .And.Contain(customer.LastName)
            .And.Contain(customer.Email)
            .And.Contain(customer.Id.ToString(CultureInfo.InvariantCulture))
            .And.Contain("un mes");
        mail.Body.Should().ContainEquivalentOf("ficha de clienta");
    }

    [Fact]
    public async Task El_email_no_lleva_notas_ni_alergias()
    {
        var org = await factory.CreateOrganizationAsync();
        var customer = await factory.CreateCustomerAsync(org);
        var author = await factory.CreateEmployeeAsync(org);
        await using (var scope = factory.CreateTenantScope(org))
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.CustomerNotes.Add(new CustomerNote
            {
                OrganizationId = org,
                CustomerId = customer.Id,
                EmployeeId = author.Id,
                Note = "NOTA-INTERNA-CONFIDENCIAL",
            });
            db.CustomerAllergies.Add(new CustomerAllergy
            {
                OrganizationId = org,
                CustomerId = customer.Id,
                AllergyDescription = "ALERGIA-AL-LATEX",
                Severity = "high",
            });
            await db.SaveChangesAsync();
        }

        var token = await factory.TokenForAsync(org, customer.Id);

        (await Request(org, token)).Status.Should().Be(HttpStatusCode.OK);

        var mail = SentTo(await OrganizationEmailAsync(org)).Single();
        mail.Body.Should().NotContain("NOTA-INTERNA-CONFIDENCIAL").And.NotContain("ALERGIA-AL-LATEX");
    }

    [Fact]
    public async Task Una_empleada_tambien_puede_pedirla_y_el_email_lo_dice()
    {
        var org = await factory.CreateOrganizationAsync();
        var employee = await factory.CreateEmployeeAsync(org);
        var token = await factory.TokenForAsync(org, employee.Id);

        var result = await Request(org, token);

        result.Status.Should().Be(HttpStatusCode.OK);
        var mail = SentTo(await OrganizationEmailAsync(org)).Single();
        mail.Body.Should().Contain(employee.Email);
        mail.Body.Should().ContainEquivalentOf("ficha de empleada");
    }

    [Fact]
    public async Task No_borra_ni_da_de_baja_nada()
    {
        var org = await factory.CreateOrganizationAsync();
        var customer = await factory.CreateCustomerAsync(org);
        var token = await factory.TokenForAsync(org, customer.Id);

        (await Request(org, token)).Status.Should().Be(HttpStatusCode.OK);

        await using var scope = factory.CreateTenantScope(org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Customers.AsNoTracking().SingleAsync(c => c.Id == customer.Id)).IsActive.Should().BeTrue();
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == customer.Id);
        (user.LockoutEnd is null || user.LockoutEnd <= DateTimeOffset.UtcNow).Should().BeTrue();
    }

    [Fact]
    public async Task Un_centro_sin_email_de_contacto_da_409_y_no_envia_nada()
    {
        var org = await factory.CreateOrganizationAsync();
        var customer = await factory.CreateCustomerAsync(org);
        await using (var scope = factory.CreateTenantScope(org))
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var organization = await db.Organizations.SingleAsync(o => o.Id == org);
            organization.Email = string.Empty;
            await db.SaveChangesAsync();
        }

        var token = await factory.TokenForAsync(org, customer.Id);
        var sentBefore = factory.Emails.Sent.Count(m => m.Subject == Subject && m.Body.Contains(customer.Email));

        var result = await Request(org, token);

        result.Status.Should().Be(HttpStatusCode.Conflict);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.GenConflict);
        factory.Emails.Sent.Count(m => m.Subject == Subject && m.Body.Contains(customer.Email)).Should().Be(sentBefore);
    }

    [Fact]
    public async Task El_email_va_al_centro_de_la_cuenta_y_no_a_otro()
    {
        var orgA = await factory.CreateOrganizationAsync();
        var orgB = await factory.CreateOrganizationAsync();
        var customer = await factory.CreateCustomerAsync(orgB);
        var token = await factory.TokenForAsync(orgB, customer.Id);

        (await Request(orgB, token)).Status.Should().Be(HttpStatusCode.OK);

        SentTo(await OrganizationEmailAsync(orgB)).Should().ContainSingle();
        SentTo(await OrganizationEmailAsync(orgA)).Should().BeEmpty();
    }
}
