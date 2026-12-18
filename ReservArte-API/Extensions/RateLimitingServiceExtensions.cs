using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using ReservArte.API.Middleware;
using ReservArte.API.Options;
using ReservArte.Shared.Api;

namespace ReservArte.API.Extensions;

public static class RateLimitingServiceExtensions
{
    // Políticas nombradas que los endpoints referencian con [EnableRateLimiting]
    public const string LoginPolicy = "auth-login";
    public const string MfaVerifyPolicy = "auth-mfa-verify";
    public const string AppointmentLinksPolicy = "appointment-links";
    public const string RegisterPolicy = "auth-register";
    public const string ExternalChallengePolicy = "auth-external-challenge";

    /// <summary>
    /// Rate limiting nativo de .NET 8 (vol. 1 §4.4.3): protege los endpoints
    /// de autenticación contra fuerza bruta. Ventana fija de 1 hora,
    /// particionada por IP de cliente (el límite es por origen, no global):
    /// 10/h en login, 20/h en mfa/verify y 30/h en los enlaces del
    /// recordatorio. El rechazo devuelve 429 con el
    /// envelope y error.code GEN_RATE_LIMITED.
    /// El vol. 2 §9.3.1 documenta un enfoque alternativo con la librería
    /// AspNetCoreRateLimit; aquí se usa el middleware del framework.
    /// </summary>
    public static IServiceCollection AddRateLimiting(this IServiceCollection services)
    {
        services.AddOptions<RateLimitingOptions>()
            .BindConfiguration(RateLimitingOptions.SectionName)
            .Validate(o => o.LoginPerHour > 0, "RateLimiting:LoginPerHour debe ser mayor que 0.")
            .Validate(o => o.MfaVerifyPerHour > 0, "RateLimiting:MfaVerifyPerHour debe ser mayor que 0.")
            .Validate(o => o.RegisterPerDay > 0, "RateLimiting:RegisterPerDay debe ser mayor que 0.")
            .Validate(o => o.OAuthChallengePerHour > 0, "RateLimiting:OAuthChallengePerHour debe ser mayor que 0.")
            .Validate(o => o.GlobalPerMinute > 0, "RateLimiting:GlobalPerMinute debe ser mayor que 0.")
            .ValidateOnStart();

        // Los límites se leen al construir las opciones del limitador, ya con la configuración cargada.
        services.AddRateLimiter(_ => { });
        services.AddOptions<RateLimiterOptions>().Configure<IOptions<RateLimitingOptions>>((options, limits) =>
        {
            options.AddPolicy(LoginPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetClientIp(context),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limits.Value.LoginPerHour,
                        Window = TimeSpan.FromHours(1),
                    }));

            options.AddPolicy(MfaVerifyPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetClientIp(context),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limits.Value.MfaVerifyPerHour,
                        Window = TimeSpan.FromHours(1),
                    }));

            // Enlaces del recordatorio (RA-869d7f61y, H-56): 30/h por IP, el
            // doble del resto de endpoints sin sesión, para que el envío de
            // recordatorios de una clienta no agote el límite.
            options.AddPolicy(AppointmentLinksPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetClientIp(context),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 30,
                        Window = TimeSpan.FromHours(1),
                    }));

            options.AddPolicy(RegisterPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetClientIp(context),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limits.Value.RegisterPerDay,
                        Window = TimeSpan.FromDays(1),
                    }));

            options.AddPolicy(ExternalChallengePolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetClientIp(context),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limits.Value.OAuthChallengePerHour,
                        Window = TimeSpan.FromHours(1),
                    }));

            // Límite global por IP para todo /api/* (el health queda fuera)
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                var path = context.Request.Path;
                if (!path.StartsWithSegments("/api")
                    || path.StartsWithSegments("/api/v1/health"))
                {
                    return RateLimitPartition.GetNoLimiter("sin-limite");
                }

                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetClientIp(context),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limits.Value.GlobalPerMinute,
                        Window = TimeSpan.FromMinutes(1),
                    });
            });

            // Respuesta unificada al superar el límite: 429 + envelope
            options.OnRejected = async (context, cancellationToken) =>
            {
                // Cabecera Retry-After si el limitador informa de la espera
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)retryAfter.TotalSeconds).ToString();
                }

                await ApiErrorWriter.WriteAsync(
                    context.HttpContext,
                    ErrorCodes.GenRateLimited,
                    "Has superado el número de intentos permitidos. Inténtalo de nuevo más tarde.",
                    cancellationToken: cancellationToken);
            };
        });

        return services;
    }

    // IP de cliente como clave de partición. En producción tras proxy/CDN,
    // la IP real llega en cabeceras (X-Forwarded-For); su tratamiento se
    // afinará con la configuración de proxy de las tareas de infra.
    private static string GetClientIp(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
