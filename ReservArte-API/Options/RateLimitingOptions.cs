namespace ReservArte.API.Options;

/// <summary>Sección <c>RateLimiting</c>: intentos por hora y por IP en los endpoints de autenticación.</summary>
public class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    /// <summary>Intentos de login por hora y por IP.</summary>
    public int LoginPerHour { get; set; } = 10;

    /// <summary>Verificaciones de MFA por hora y por IP.</summary>
    public int MfaVerifyPerHour { get; set; } = 20;
}
