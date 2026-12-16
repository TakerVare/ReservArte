using Microsoft.AspNetCore.Http;

namespace ReservArte.API.Auth;

/// <summary>
/// Cookie httpOnly del refresh token (D-17, H-64): nombre <c>ra_refresh</c>,
/// <c>SameSite=Strict</c> y acotada a <c>/api/v1/auth</c>, de modo que solo los
/// endpoints de autenticación pueden fijarla o leerla. El valor viaja codificado
/// como URL (lo hace ASP.NET); <see cref="Read"/> lo descodifica.
/// </summary>
public static class RefreshTokenCookie
{
    public const string Name = "ra_refresh";

    private const string Path = "/api/v1/auth";

    /// <summary>Fecha del borrado: época Unix, la cookie caduca al instante.</summary>
    private static readonly DateTime Epoch = new(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Fija la cookie con el token y su caducidad. <paramref name="secure"/> se
    /// decide fuera: en Development la API va por HTTP y la cookie sin Secure
    /// no llegaría al navegador.
    /// </summary>
    public static void Append(HttpResponse response, string token, DateTime expiresUtc, bool secure) =>
        SetCookie(response, token, expiresUtc, secure);

    /// <summary>Caduca la cookie en la misma ruta (logout y refresh fallidos).</summary>
    public static void Delete(HttpResponse response, bool secure) =>
        SetCookie(response, string.Empty, Epoch, secure);

    /// <summary>Devuelve el token de la cookie, o <c>null</c> si no hay o está vacía.</summary>
    public static string? Read(HttpRequest request)
    {
        var value = request.Cookies[Name];
        return string.IsNullOrEmpty(value) ? null : value;
    }

    private static void SetCookie(HttpResponse response, string value, DateTime expiresUtc, bool secure) =>
        response.Cookies.Append(Name, value, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Strict,
            Path = Path,
            Expires = expiresUtc,
            Secure = secure,
        });
}
