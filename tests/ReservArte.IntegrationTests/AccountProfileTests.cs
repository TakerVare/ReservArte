using System.Net;
using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReservArte.Domain.Entities;
using ReservArte.Infrastructure.Persistence;
using ReservArte.IntegrationTests.Infrastructure;
using ReservArte.Shared.Api;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Perfil propio (1an3ckthc93, H-71): <c>GET</c> y <c>PUT /api/v1/account/profile</c>. La cuenta
/// sale del token, nunca del cuerpo ni de la ruta; editar sincroniza la ficha de clienta y la de
/// empleada con el mismo Id, y el email no se cambia aquí.
/// </summary>
[Collection(ApiCollection.Name)]
public class AccountProfileTests(ApiFactory factory)
{
    private const string Profile = "/api/v1/account/profile";

    private Task<ApiResult> Get(Guid org, string? token) =>
        factory.SendAsync(HttpMethod.Get, Profile, org, token);

    private Task<ApiResult> Put(Guid org, string? token, object body) =>
        factory.SendAsync(HttpMethod.Put, Profile, org, token, body);

    private static IEnumerable<string?> ErrorFields(ApiResult result) =>
        result.Body.GetProperty("error").GetProperty("details").EnumerateArray()
            .Select(d => d.GetProperty("field").GetString());

    private async Task<User> UserAsync(Guid org, int id)
    {
        await using var scope = factory.CreateTenantScope(org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Users.AsNoTracking().SingleAsync(u => u.Id == id);
    }

    private async Task<Customer> CustomerAsync(Guid org, int id)
    {
        await using var scope = factory.CreateTenantScope(org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Customers.AsNoTracking().SingleAsync(c => c.Id == id);
    }

    private async Task<Employee> EmployeeAsync(Guid org, int id)
    {
        await using var scope = factory.CreateTenantScope(org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Employees.AsNoTracking().SingleAsync(e => e.Id == id);
    }

    private async Task AddPasswordAsync(Guid org, int id)
    {
        await using var scope = factory.CreateTenantScope(org);
        var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var user = (await users.FindByIdAsync(id.ToString()))!;
        (await users.AddPasswordAsync(user, "Clave-segura-1")).Succeeded.Should().BeTrue();
    }

    /// <summary>Ficha de clienta para una cuenta de personal (misma persona, mismo Id).</summary>
    private async Task AddCustomerRecordAsync(Guid org, Employee employee)
    {
        await using var scope = factory.CreateTenantScope(org);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Customers.Add(new Customer
        {
            Id = employee.Id,
            OrganizationId = org,
            FirstName = employee.FirstName,
            LastName = employee.LastName,
            Email = employee.Email,
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Sin_token_da_401_con_envelope()
    {
        var get = await Get(TestData.OrgA, null);
        var put = await Put(TestData.OrgA, null, new { firstName = "Ana", lastName = "Ruiz", phone = (string?)null });

        get.Status.Should().Be(HttpStatusCode.Unauthorized);
        get.ShouldBeEnvelope(success: false);
        put.Status.Should().Be(HttpStatusCode.Unauthorized);
        put.ShouldBeEnvelope(success: false);
    }

    [Fact]
    public async Task La_clienta_lee_su_propio_perfil()
    {
        var org = await factory.CreateOrganizationAsync();
        var customer = await factory.CreateCustomerAsync(org);
        var token = await factory.TokenForAsync(org, customer.Id);

        var result = await Get(org, token);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Data.GetProperty("id").GetInt32().Should().Be(customer.Id);
        result.Data.GetProperty("email").GetString().Should().Be(customer.Email);
        result.Data.GetProperty("firstName").GetString().Should().Be(customer.FirstName);
        result.Data.GetProperty("lastName").GetString().Should().Be(customer.LastName);
        result.Data.GetProperty("phone").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
        result.Data.GetProperty("rol").GetString().Should().Be(Roles.Customer);
        result.Data.GetProperty("twoFactorEnabled").GetBoolean().Should().BeFalse();
        result.Data.GetProperty("hasPassword").GetBoolean().Should().BeFalse();
        result.Data.GetProperty("hasCustomerProfile").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task La_empleada_lee_su_perfil_con_contrasena_y_sin_ficha_de_clienta()
    {
        var org = await factory.CreateOrganizationAsync();
        var employee = await factory.CreateEmployeeAsync(org, Roles.Manager);
        await AddPasswordAsync(org, employee.Id);
        var token = await factory.TokenForAsync(org, employee.Id);

        var result = await Get(org, token);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Data.GetProperty("id").GetInt32().Should().Be(employee.Id);
        result.Data.GetProperty("rol").GetString().Should().Be(Roles.Manager);
        result.Data.GetProperty("hasPassword").GetBoolean().Should().BeTrue();
        result.Data.GetProperty("hasCustomerProfile").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Editar_normaliza_el_telefono_y_sincroniza_la_ficha_de_clienta()
    {
        var org = await factory.CreateOrganizationAsync();
        var customer = await factory.CreateCustomerAsync(org);
        var token = await factory.TokenForAsync(org, customer.Id);

        var result = await Put(org, token, new { firstName = "  Lucía ", lastName = " Gómez Pérez ", phone = "612 345 678" });

        result.Status.Should().Be(HttpStatusCode.OK);
        result.ShouldBeEnvelope(success: true);
        result.Data.GetProperty("firstName").GetString().Should().Be("Lucía");
        result.Data.GetProperty("lastName").GetString().Should().Be("Gómez Pérez");
        result.Data.GetProperty("phone").GetString().Should().Be("+34612345678");

        var user = await UserAsync(org, customer.Id);
        user.FirstName.Should().Be("Lucía");
        user.LastName.Should().Be("Gómez Pérez");
        user.PhoneNumber.Should().Be("+34612345678");

        var record = await CustomerAsync(org, customer.Id);
        record.FirstName.Should().Be("Lucía");
        record.LastName.Should().Be("Gómez Pérez");
        record.Phone.Should().Be("+34612345678");

        var again = await Get(org, token);
        again.Data.GetProperty("phone").GetString().Should().Be("+34612345678");
    }

    [Fact]
    public async Task Editar_una_cuenta_de_personal_sincroniza_la_ficha_de_empleada_y_la_de_clienta()
    {
        var org = await factory.CreateOrganizationAsync();
        var employee = await factory.CreateEmployeeAsync(org);
        await AddCustomerRecordAsync(org, employee);
        var token = await factory.TokenForAsync(org, employee.Id);

        var result = await Put(org, token, new { firstName = "Marta", lastName = "Sanz", phone = "+34 699 111 222" });

        result.Status.Should().Be(HttpStatusCode.OK);
        result.Data.GetProperty("hasCustomerProfile").GetBoolean().Should().BeTrue();

        var staff = await EmployeeAsync(org, employee.Id);
        staff.FirstName.Should().Be("Marta");
        staff.LastName.Should().Be("Sanz");
        staff.Phone.Should().Be("+34699111222");

        var record = await CustomerAsync(org, employee.Id);
        record.FirstName.Should().Be("Marta");
        record.Phone.Should().Be("+34699111222");

        (await UserAsync(org, employee.Id)).Rol.Should().Be(Roles.Employee);
    }

    [Fact]
    public async Task Vaciar_el_telefono_lo_deja_nulo_en_la_cuenta_y_en_la_ficha()
    {
        var org = await factory.CreateOrganizationAsync();
        var customer = await factory.CreateCustomerAsync(org);
        var token = await factory.TokenForAsync(org, customer.Id);
        (await Put(org, token, new { firstName = "Ana", lastName = "Ruiz", phone = "612345678" }))
            .Status.Should().Be(HttpStatusCode.OK);

        var result = await Put(org, token, new { firstName = "Ana", lastName = "Ruiz", phone = "  " });

        result.Status.Should().Be(HttpStatusCode.OK);
        result.Data.GetProperty("phone").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
        (await UserAsync(org, customer.Id)).PhoneNumber.Should().BeNull();
        (await CustomerAsync(org, customer.Id)).Phone.Should().BeNull();
    }

    [Fact]
    public async Task El_email_no_se_cambia_aunque_llegue_en_el_cuerpo()
    {
        var org = await factory.CreateOrganizationAsync();
        var customer = await factory.CreateCustomerAsync(org);
        var token = await factory.TokenForAsync(org, customer.Id);

        var result = await Put(org, token, new
        {
            firstName = "Ana",
            lastName = "Ruiz",
            phone = (string?)null,
            email = "otra@example.com",
        });

        result.Status.Should().Be(HttpStatusCode.OK);
        result.Data.GetProperty("email").GetString().Should().Be(customer.Email);
        (await UserAsync(org, customer.Id)).Email.Should().Be(customer.Email);
        (await CustomerAsync(org, customer.Id)).Email.Should().Be(customer.Email);
    }

    [Theory]
    [InlineData("", "Ruiz", null, "firstName")]
    [InlineData("Ana", "  ", null, "lastName")]
    [InlineData("Ana", "Ruiz", "abc-def", "phone")]
    public async Task Datos_no_validos_dan_400_en_su_campo_y_no_cambian_nada(
        string firstName, string lastName, string? phone, string field)
    {
        var org = await factory.CreateOrganizationAsync();
        var customer = await factory.CreateCustomerAsync(org);
        var token = await factory.TokenForAsync(org, customer.Id);

        var result = await Put(org, token, new { firstName, lastName, phone });

        result.Status.Should().Be(HttpStatusCode.BadRequest);
        result.ShouldBeEnvelope(success: false);
        result.ErrorCode.Should().Be(ErrorCodes.GenValidationFailed);
        ErrorFields(result).Should().Contain(field);
        (await UserAsync(org, customer.Id)).FirstName.Should().Be(customer.FirstName);
    }

    [Fact]
    public async Task Un_nombre_de_mas_de_100_caracteres_da_400()
    {
        var org = await factory.CreateOrganizationAsync();
        var customer = await factory.CreateCustomerAsync(org);
        var token = await factory.TokenForAsync(org, customer.Id);

        var result = await Put(org, token, new { firstName = new string('a', 101), lastName = "Ruiz", phone = (string?)null });

        result.Status.Should().Be(HttpStatusCode.BadRequest);
        ErrorFields(result).Should().Contain("firstName");
    }

    [Fact]
    public async Task Cada_cuenta_ve_y_edita_solo_su_perfil_y_el_token_de_otro_centro_da_403()
    {
        var orgA = await factory.CreateOrganizationAsync();
        var orgB = await factory.CreateOrganizationAsync();
        var customerA = await factory.CreateCustomerAsync(orgA);
        var customerB = await factory.CreateCustomerAsync(orgB);
        var tokenB = await factory.TokenForAsync(orgB, customerB.Id);

        var own = await Get(orgB, tokenB);
        own.Data.GetProperty("id").GetInt32().Should().Be(customerB.Id);

        var edit = await Put(orgB, tokenB, new { firstName = "Berta", lastName = "B", phone = (string?)null });
        edit.Status.Should().Be(HttpStatusCode.OK);

        var crossed = await Get(orgA, tokenB);
        crossed.Status.Should().Be(HttpStatusCode.Forbidden);
        crossed.ShouldBeEnvelope(success: false);
        crossed.ErrorCode.Should().Be(ErrorCodes.OrgTenantMismatch);

        (await UserAsync(orgA, customerA.Id)).FirstName.Should().Be(customerA.FirstName);
        (await CustomerAsync(orgA, customerA.Id)).FirstName.Should().Be(customerA.FirstName);
    }

    [Fact]
    public async Task Me_conserva_su_forma()
    {
        var org = await factory.CreateOrganizationAsync();
        var customer = await factory.CreateCustomerAsync(org);
        var token = await factory.TokenForAsync(org, customer.Id);

        var result = await factory.SendAsync(HttpMethod.Get, "/api/v1/account/me", org, token);

        result.Status.Should().Be(HttpStatusCode.OK);
        result.Data.GetProperty("id").GetString().Should().Be(customer.Id.ToString());
        result.Data.GetProperty("email").GetString().Should().Be(customer.Email);
        result.Data.GetProperty("role").GetString().Should().Be(Roles.Customer);
        result.Data.GetProperty("organizationId").GetString().Should().Be(org.ToString());
    }
}
