using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using ReservArte.API.Services;
using ReservArte.Application.Interfaces;
using ReservArte.Domain.Interfaces;
using ReservArte.Infrastructure.Options;
using ReservArte.Infrastructure.Persistence;
using ReservArte.Infrastructure.Persistence.Repositories;
using ReservArte.Infrastructure.Services;
using ReservArte.Infrastructure.Services.WhatsApp;

namespace ReservArte.API.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDatabase(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // PostgreSQL (D-28, RA-869f8pmpa). Reintentos ante fallos transitorios de conexión;
        // EfUnitOfWork abre sus transacciones dentro de la estrategia.
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                npgsqlOptions =>
                {
                    npgsqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 3,
                        maxRetryDelay: TimeSpan.FromSeconds(5),
                        errorCodesToAdd: null);
                    npgsqlOptions.CommandTimeout(30);
                }));

        // Data Protection con las claves en la base (H-62): sobreviven a rehacer la EC2 y las
        // comparten todas las instancias. El nombre de aplicación fijo evita que cambien con la
        // ruta de despliegue. Cifra los secretos de los centros (ISecretProtector) y los tokens
        // de Identity.
        services.AddDataProtection()
            .SetApplicationName("ReservArte")
            .PersistKeysToDbContext<AppDbContext>();
        services.AddSingleton<ISecretProtector, DataProtectionSecretProtector>();

        return services;
    }

    /// <summary>
    /// Repositorios de acceso a datos. Scoped como el DbContext: comparten la
    /// unidad de trabajo de la petición.
    /// </summary>
    public static IServiceCollection AddRepositories(this IServiceCollection services)
    {
        services.AddScoped<IEmployeeRepository, EmployeeRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IServiceRepository, ServiceRepository>();
        services.AddScoped<IServicePackageRepository, ServicePackageRepository>();
        services.AddScoped<IAppointmentRepository, AppointmentRepository>();
        services.AddScoped<IOrganizationRepository, OrganizationRepository>();
        services.AddScoped<IOrganizationSettingsRepository, OrganizationSettingsRepository>();
        services.AddScoped<IReminderRepository, ReminderRepository>();

        // Transacciones que abarcan ficha y cuenta de Identity (RA-869f1811u).
        // Scoped como el contexto: comparte el AppDbContext con el repositorio
        // y con el UserManager, que es lo que permite abarcarlos a todos.
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();

        return services;
    }

    /// <summary>
    /// Servicios de aplicación (casos de uso). Los mapeos entidad → DTO son clases
    /// estáticas de Mapperly (Application/Mapping) generadas al compilar: no se registran.
    /// </summary>
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        // Usuario de la petición (claims del JWT) para las reglas que dependen
        // de quién llama. AddHttpContextAccessor es idempotente.
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();

        // Reloj del sistema. Inyectarlo en vez de llamar a DateTime.UtcNow deja
        // probar sin esperar: la disponibilidad descarta los huecos ya pasados,
        // así que sus tests necesitan fijar qué hora es (RA-869d7f4rd).
        services.AddSingleton(TimeProvider.System);

        // Zona horaria del centro (RA-869f74u7y). Scoped: recuerda la zona de la petición.
        services.AddScoped<IBusinessClock, BusinessClock>();

        // WhatsApp por WAHA (H-51, 1an3ckth3vv A2): un servidor WAHA Core por
        // centro, asignado por el operador en `WhatsApp:Waha:Servers:{organizationId}`.
        services.AddOptions<WahaOptions>().BindConfiguration(WahaOptions.SectionName);
        services.AddSingleton<IWahaServerResolver, WahaServerResolver>();
        services.AddHttpClient<IWhatsAppSender, WahaWhatsAppSender>();

        // Sesión de WAHA del centro (H-51, 1an3cktg5xr): arrancar, estado y QR.
        // Cliente tipado; el servidor de cada centro sale del resolver anterior.
        services.AddHttpClient<IWahaSessionService, WahaSessionService>();

        // WhatsApp por la Cloud API oficial de Meta (H-51, 1an3cktg5xm). Cliente tipado, como
        // CaptchaService. Se suma al de WAHA: GetServices<IWhatsAppSender> da los dos.
        services.AddOptions<MetaWhatsAppOptions>().BindConfiguration(MetaWhatsAppOptions.SectionName);
        services.AddHttpClient<IWhatsAppSender, MetaWhatsAppSender>();

        // Comprobar la conexión con Meta (H-51, H-62, 1an3cktg5xt): número y
        // token del centro contra la Graph API. Cliente tipado con los mismos
        // MetaWhatsAppOptions que el remitente.
        services.AddHttpClient<IMetaStatusService, MetaStatusService>();

        // El remitente que elige el centro (H-51, 1an3cktg5xp): el cuyo Provider
        // coincide con su fila de configuración; lo usa ReminderService para el
        // canal WhatsApp.
        services.AddScoped<IWhatsAppSenderResolver, WhatsAppSenderResolver>();

        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IEmployeeService, EmployeeService>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<IServiceCatalogService, ServiceCatalogService>();
        services.AddScoped<IServicePackageService, ServicePackageService>();
        services.AddScoped<IAvailabilityService, AvailabilityService>();
        services.AddScoped<IServiceAvailabilityService, ServiceAvailabilityService>();
        services.AddScoped<IAppointmentService, AppointmentService>();
        services.AddScoped<IAppointmentBookingService, AppointmentBookingService>();
        services.AddScoped<IOrganizationSettingsService, OrganizationSettingsService>();
        services.AddScoped<IAppointmentLinkService, AppointmentLinkService>();
        services.AddScoped<IReminderConfigurationService, ReminderConfigurationService>();
        services.AddScoped<IReminderService, ReminderService>();
        services.AddScoped<IWhatsAppSettingsService, WhatsAppSettingsService>();

        return services;
    }
}
