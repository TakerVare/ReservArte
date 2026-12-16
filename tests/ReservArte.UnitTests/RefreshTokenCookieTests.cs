using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using ReservArte.API.Auth;
using Xunit;

namespace ReservArte.UnitTests;

/// <summary>
/// La cookie del refresh token (`1an3cktg5zd`, H-64): nombre <c>ra_refresh</c>,
/// <c>HttpOnly; SameSite=Strict; Path=/api/v1/auth</c>, <c>Secure</c> según se pida (fuera de
/// Development), borrado con la misma ruta y lectura de la petición. Tests de aceptación escritos por
/// Claude (H-69): el implementador no los modifica.
/// </summary>
public class RefreshTokenCookieTests
{
    private static readonly DateTime Expiry = new(2031, 3, 3, 9, 30, 0, DateTimeKind.Utc);

    private static string SetCookie(HttpContext context) => context.Response.Headers.SetCookie.ToString();

    [Fact]
    public void El_nombre_de_la_cookie_es_ra_refresh()
    {
        RefreshTokenCookie.Name.Should().Be("ra_refresh");
    }

    [Fact]
    public void Append_con_secure_fija_todos_los_atributos_de_H_64()
    {
        var context = new DefaultHttpContext();

        RefreshTokenCookie.Append(context.Response, "token-123", Expiry, secure: true);

        var header = SetCookie(context);
        header.Should().StartWith("ra_refresh=token-123;");
        var attributes = header.Split(';').Skip(1).Select(a => a.Trim().ToLowerInvariant()).ToList();
        attributes.Should().Contain(["httponly", "secure", "samesite=strict", "path=/api/v1/auth"]);
        attributes.Should().Contain("expires=mon, 03 mar 2031 09:30:00 gmt");
    }

    [Fact]
    public void Append_sin_secure_no_lleva_Secure()
    {
        var context = new DefaultHttpContext();

        RefreshTokenCookie.Append(context.Response, "token-123", Expiry, secure: false);

        var attributes = SetCookie(context).Split(';').Skip(1).Select(a => a.Trim().ToLowerInvariant()).ToList();
        attributes.Should().NotContain("secure");
        attributes.Should().Contain(["httponly", "samesite=strict", "path=/api/v1/auth"]);
    }

    [Fact]
    public void Delete_caduca_la_cookie_en_la_misma_ruta()
    {
        var context = new DefaultHttpContext();

        RefreshTokenCookie.Delete(context.Response, secure: true);

        var header = SetCookie(context);
        header.Should().StartWith("ra_refresh=;");
        var attributes = header.Split(';').Skip(1).Select(a => a.Trim().ToLowerInvariant()).ToList();
        attributes.Should().Contain("path=/api/v1/auth");
        attributes.Should().Contain(a => a.StartsWith("expires=thu, 01 jan 1970", StringComparison.Ordinal));
    }

    [Fact]
    public void Read_devuelve_el_valor_de_la_cookie()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = "otra=1; ra_refresh=token-abc; mas=2";

        RefreshTokenCookie.Read(context.Request).Should().Be("token-abc");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("otra=1")]
    [InlineData("ra_refresh=")]
    public void Read_sin_cookie_o_vacia_devuelve_null(string? cookieHeader)
    {
        var context = new DefaultHttpContext();
        if (cookieHeader is not null)
        {
            context.Request.Headers.Cookie = cookieHeader;
        }

        RefreshTokenCookie.Read(context.Request).Should().BeNull();
    }
}
