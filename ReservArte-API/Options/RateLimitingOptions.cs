namespace ReservArte.API.Options;

/// <summary>Sección <c>RateLimiting</c>: intentos por hora y por IP en los endpoints de autenticación.</summary>
public class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    /// <summary>Intentos de login por hora y por IP.</summary>
    public int LoginPerHour { get; set; } = 10;

    /// <summary>Verificaciones de MFA por hora y por IP.</summary>
    public int MfaVerifyPerHour { get; set; } = 20;

    /// <summary>Registros por día y por IP.</summary>
    public int RegisterPerDay { get; set; } = 5;

    /// <summary>Retos OAuth (inicio del login social) por hora y por IP.</summary>
    public int OAuthChallengePerHour { get; set; } = 30;

    /// <summary>Peticiones por minuto y por IP a todo <c>/api/*</c> (salvo el health).</summary>
    public int GlobalPerMinute { get; set; } = 100;
}
