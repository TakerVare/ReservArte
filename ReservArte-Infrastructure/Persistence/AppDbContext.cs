using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ReservArte.Domain.Entities;
using ReservArte.Domain.Interfaces;
using ReservArte.Infrastructure.Persistence.Configurations;

namespace ReservArte.Infrastructure.Persistence;

// UserLogin en vez de IdentityUserLogin<int>: el vínculo de login social lleva
// la organización en su clave (RA-869f1xc0u).
public class AppDbContext
    : IdentityUserContext<User, int, IdentityUserClaim<int>, UserLogin, IdentityUserToken<int>>,
      IDataProtectionKeyContext
{
    private readonly ICurrentOrganizationService? _currentOrganization;

    /// <summary>
    /// Profundidad del ámbito de sistema (869f6r5vy). Mayor que cero, los
    /// filtros de tenant no restringen; a cero, sin organización no se ve
    /// ninguna fila. Es un contador para que los ámbitos anidados no se cierren
    /// unos a otros.
    /// </summary>
    private int _systemScopeDepth;

    /// <summary>
    /// Constructor sin tenant: herramientas de EF (migraciones) y tests. Los
    /// filtros quedan CERRADOS: para leer de todas las organizaciones hay que
    /// entrar en el ámbito de sistema (<see cref="ForSystem"/> o
    /// <see cref="EnterSystemScope"/>).
    /// </summary>
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    /// <summary>
    /// Constructor usado en ejecución: recibe el tenant resuelto por
    /// TenantMiddleware para alimentar los query filters globales. Sin
    /// organización resuelta, los filtros no devuelven ninguna fila (869f6r5vy).
    /// </summary>
    public AppDbContext(
        DbContextOptions<AppDbContext> options,
        ICurrentOrganizationService currentOrganization) : base(options)
    {
        _currentOrganization = currentOrganization;
    }

    /// <summary>
    /// Tenant activo, o null fuera de una petición. Se lee dentro de los query
    /// filters, por lo que EF lo traduce a un parámetro evaluado en CADA
    /// consulta, no una sola vez al construir el modelo.
    /// </summary>
    private Guid? CurrentOrganizationId => _currentOrganization?.OrganizationId;

    /// <summary>Hay un ámbito de sistema abierto: los filtros de tenant no restringen.</summary>
    private bool InSystemScope => _systemScopeDepth > 0;

    /// <summary>
    /// Abre el ámbito de sistema (869f6r5vy): mientras dure, los filtros de
    /// tenant no restringen y se ven todas las organizaciones. Es el ÚNICO punto
    /// para hacerlo y solo vale para procesos sin petición que necesitan ver
    /// varios centros: el seeder de desarrollo y, con Hangfire, el job que busca
    /// los recordatorios pendientes (que después fija el tenant de cada cita con
    /// <see cref="ICurrentOrganizationService.SetOrganization"/> antes de leer
    /// sus datos). Una petición HTTP nunca debe usarlo. <paramref name="reason"/>
    /// no se usa: obliga a decir el porqué en la llamada y permite buscarlas.
    /// </summary>
    public IDisposable EnterSystemScope(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        _systemScopeDepth++;
        return new SystemScope(this);
    }

    /// <summary>
    /// Contexto sin tenant en ámbito de sistema durante toda su vida, para
    /// herramientas y tests que preparan o comprueban datos de varios centros.
    /// </summary>
    public static AppDbContext ForSystem(DbContextOptions<AppDbContext> options, string reason)
    {
        var context = new AppDbContext(options);
        context.EnterSystemScope(reason);
        return context;
    }

    private sealed class SystemScope(AppDbContext context) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            context._systemScopeDepth--;
        }
    }

    // ── Sprint 1: tablas base ─────────────────────────────────────────────
    // El DbSet de Users lo aporta la base IdentityUserContext (AspNetUsers)
    public DbSet<Organization> Organizations => Set<Organization>();

    /// <summary>Configuración del centro, una fila por organización (RA-869f74u7y).</summary>
    public DbSet<OrganizationSettings> OrganizationSettings => Set<OrganizationSettings>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<EmployeeAvailability> EmployeeAvailabilities => Set<EmployeeAvailability>();
    public DbSet<EmployeeException> EmployeeExceptions => Set<EmployeeException>();

    // Clientes (RA-869d7f32r)
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerNote> CustomerNotes => Set<CustomerNote>();
    public DbSet<CustomerAllergy> CustomerAllergies => Set<CustomerAllergy>();
    public DbSet<CustomerConsent> CustomerConsents => Set<CustomerConsent>();

    // Catálogo de servicios (RA-869d7f3z0)
    public DbSet<Service> Services => Set<Service>();
    public DbSet<ServiceCategory> ServiceCategories => Set<ServiceCategory>();
    public DbSet<ServiceVariation> ServiceVariations => Set<ServiceVariation>();
    public DbSet<ServicePricing> ServicePricings => Set<ServicePricing>();
    public DbSet<ServicePackage> ServicePackages => Set<ServicePackage>();
    public DbSet<ServicePackageItem> ServicePackageItems => Set<ServicePackageItem>();

    /// <summary>Tabla puente `EmployeeServices` (RA-869f17y7n).</summary>
    public DbSet<EmployeeServiceAssignment> EmployeeServices => Set<EmployeeServiceAssignment>();

    // Citas (RA-869d7f4j8)
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<AppointmentServiceItem> AppointmentServiceItems => Set<AppointmentServiceItem>();

    /// <summary>
    /// Lista de espera. Se mapea aquí, con las citas, aunque su repositorio y
    /// sus endpoints lleguen en RA-869f2yh9b: así no hace falta una segunda
    /// migración para una tabla que ya está diseñada.
    /// </summary>
    public DbSet<WaitingList> WaitingLists => Set<WaitingList>();

    // Recordatorios (RA-869d7f5wx): solo el esquema; el job y los endpoints
    // llegan con RA-869d7f5zq y siguientes.
    public DbSet<OrganizationWhatsAppSettings> OrganizationWhatsAppSettings => Set<OrganizationWhatsAppSettings>();

    /// <summary>
    /// Claves de ASP.NET Core Data Protection (H-62): cifran los secretos de los centros (el token de
    /// Meta) y los tokens de Identity. Tabla del SISTEMA, sin <c>OrganizationId</c> ni filtro de
    /// tenant: las claves son de la aplicación, no de un centro. Van en la base para no perderse al
    /// rehacer la EC2.
    /// </summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<MessageTemplate> MessageTemplates => Set<MessageTemplate>();
    public DbSet<ReminderConfiguration> ReminderConfigurations => Set<ReminderConfiguration>();
    public DbSet<ReminderLog> ReminderLogs => Set<ReminderLog>();
    public DbSet<ConfirmationToken> ConfirmationTokens => Set<ConfirmationToken>();

    // TODO Sprint 2: Payments, ...
    // TODO Sprint 3: Photos, ...

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Mapea AspNetUsers, AspNetUserClaims, AspNetUserLogins y
        // AspNetUserTokens — la variante SIN roles de Identity, acorde
        // al alcance de la tarea (AspNetUsers + AspNetUserLogins)
        base.OnModelCreating(modelBuilder);

        // Sprint 1: ignorar todas las entidades fuera de scope.
        // EF Core las descubriría por navegaciones; se irán retirando de esta
        // lista a medida que entren en migraciones de sprints posteriores.
        // Tarjetas guardadas: se mapean con sus endpoints (RA-869d7f3fw), que
        // además les añaden OrganizationId.
        modelBuilder.Ignore<CustomerPaymentMethod>();
        // El catálogo de servicios se mapea en RA-869d7f3z0 y las citas en
        // RA-869d7f4j8. Siguen fuera las que dependen de módulos inexistentes:
        // promociones (sin subtarea), consumo de producto (inventario) y fotos
        // (necesitan el almacenamiento de imágenes, no solo la cita).
        modelBuilder.Ignore<ServicePromotion>();
        modelBuilder.Ignore<ServiceProduct>();
        modelBuilder.Ignore<ServicePhoto>();
        modelBuilder.Ignore<Payment>();
        modelBuilder.Ignore<CancellationPolicy>();
        modelBuilder.Ignore<Configuration>();
        modelBuilder.Ignore<Product>();
        modelBuilder.Ignore<ProductCategory>();
        modelBuilder.Ignore<ProductSale>();
        modelBuilder.Ignore<ProductSaleItem>();
        modelBuilder.Ignore<InventoryMovement>();

        // Sprint 1: solo las configuraciones de las tablas base
        modelBuilder.ApplyConfiguration(new OrganizationConfiguration());
        modelBuilder.ApplyConfiguration(new OrganizationSettingsConfiguration());
        modelBuilder.ApplyConfiguration(new UserConfiguration());
        modelBuilder.ApplyConfiguration(new UserLoginConfiguration());
        modelBuilder.ApplyConfiguration(new EmployeeConfiguration());
        modelBuilder.ApplyConfiguration(new RefreshTokenConfiguration());
        modelBuilder.ApplyConfiguration(new EmployeeAvailabilityConfiguration());
        modelBuilder.ApplyConfiguration(new EmployeeExceptionConfiguration());
        modelBuilder.ApplyConfiguration(new CustomerConfiguration());
        modelBuilder.ApplyConfiguration(new CustomerNoteConfiguration());
        modelBuilder.ApplyConfiguration(new CustomerAllergyConfiguration());
        modelBuilder.ApplyConfiguration(new CustomerConsentConfiguration());

        // Catálogo de servicios (RA-869d7f3z0)
        modelBuilder.ApplyConfiguration(new ServiceCategoryConfiguration());
        modelBuilder.ApplyConfiguration(new ServiceConfiguration());
        modelBuilder.ApplyConfiguration(new ServiceVariationConfiguration());
        modelBuilder.ApplyConfiguration(new ServicePricingConfiguration());
        modelBuilder.ApplyConfiguration(new ServicePackageConfiguration());
        modelBuilder.ApplyConfiguration(new ServicePackageItemConfiguration());
        modelBuilder.ApplyConfiguration(new EmployeeServiceAssignmentConfiguration());

        // Citas y lista de espera (RA-869d7f4j8)
        modelBuilder.ApplyConfiguration(new AppointmentConfiguration());
        modelBuilder.ApplyConfiguration(new AppointmentServiceItemConfiguration());
        modelBuilder.ApplyConfiguration(new WaitingListConfiguration());

        // Recordatorios (RA-869d7f5wx)
        modelBuilder.ApplyConfiguration(new MessageTemplateConfiguration());
        modelBuilder.ApplyConfiguration(new OrganizationWhatsAppSettingsConfiguration());
        modelBuilder.ApplyConfiguration(new ReminderConfigurationConfiguration());
        modelBuilder.ApplyConfiguration(new ReminderLogConfiguration());
        modelBuilder.ApplyConfiguration(new ConfirmationTokenConfiguration());

        // Aislamiento multi-tenant (RA-869f17myx): sin este filtro, una consulta
        // directa a estas tablas devolvería filas de TODAS las organizaciones,
        // porque su pertenencia al tenant solo se deducía de la FK a Employee.
        // Sin organización resuelta no se ve ninguna fila (cerrado por defecto,
        // 869f6r5vy); para ver varias organizaciones, ámbito de sistema.
        modelBuilder.Entity<EmployeeAvailability>().HasQueryFilter(
            a => InSystemScope || (CurrentOrganizationId != null && a.OrganizationId == CurrentOrganizationId));

        modelBuilder.Entity<EmployeeException>().HasQueryFilter(
            e => InSystemScope || (CurrentOrganizationId != null && e.OrganizationId == CurrentOrganizationId));

        // Resto de entidades multi-tenant (RA-869f17vet), con el mismo patrón.
        // Antes su aislamiento dependía de que cada consulta filtrara a mano, y
        // un olvido no fallaba: devolvía datos de otra organización en silencio.
        // TenantResolutionAndIsolation (tests) fija que TODA entidad mapeada con
        // OrganizationId tenga filtro, para que un módulo nuevo no nazca sin él.
        modelBuilder.Entity<Employee>().HasQueryFilter(
            e => InSystemScope || (CurrentOrganizationId != null && e.OrganizationId == CurrentOrganizationId));

        // Clientes (RA-869d7f32r). Notas, alergias y consentimientos llevan su
        // propio OrganizationId para filtrar sin JOIN con Customers (RA-869f17myx).
        modelBuilder.Entity<Customer>().HasQueryFilter(
            c => InSystemScope || (CurrentOrganizationId != null && c.OrganizationId == CurrentOrganizationId));

        modelBuilder.Entity<CustomerNote>().HasQueryFilter(
            n => InSystemScope || (CurrentOrganizationId != null && n.OrganizationId == CurrentOrganizationId));

        modelBuilder.Entity<CustomerAllergy>().HasQueryFilter(
            a => InSystemScope || (CurrentOrganizationId != null && a.OrganizationId == CurrentOrganizationId));

        modelBuilder.Entity<CustomerConsent>().HasQueryFilter(
            x => InSystemScope || (CurrentOrganizationId != null && x.OrganizationId == CurrentOrganizationId));

        // Catálogo de servicios (RA-869d7f3z0). Variaciones, tarifas, líneas de
        // paquete y asignaciones llevan su propio OrganizationId para filtrar
        // sin JOIN con Services (RA-869f17myx).
        modelBuilder.Entity<Service>().HasQueryFilter(
            s => InSystemScope || (CurrentOrganizationId != null && s.OrganizationId == CurrentOrganizationId));

        modelBuilder.Entity<ServiceCategory>().HasQueryFilter(
            c => InSystemScope || (CurrentOrganizationId != null && c.OrganizationId == CurrentOrganizationId));

        modelBuilder.Entity<ServiceVariation>().HasQueryFilter(
            v => InSystemScope || (CurrentOrganizationId != null && v.OrganizationId == CurrentOrganizationId));

        modelBuilder.Entity<ServicePricing>().HasQueryFilter(
            p => InSystemScope || (CurrentOrganizationId != null && p.OrganizationId == CurrentOrganizationId));

        modelBuilder.Entity<ServicePackage>().HasQueryFilter(
            p => InSystemScope || (CurrentOrganizationId != null && p.OrganizationId == CurrentOrganizationId));

        modelBuilder.Entity<ServicePackageItem>().HasQueryFilter(
            i => InSystemScope || (CurrentOrganizationId != null && i.OrganizationId == CurrentOrganizationId));

        modelBuilder.Entity<EmployeeServiceAssignment>().HasQueryFilter(
            a => InSystemScope || (CurrentOrganizationId != null && a.OrganizationId == CurrentOrganizationId));

        // Citas (RA-869d7f4j8). La línea de cita lleva su propio OrganizationId
        // para filtrar sin JOIN con Appointments (RA-869f17myx); si no lo
        // llevara, EF avisaría de que la dependiente filtra distinto que su
        // principal y las consultas por línea verían citas de otro centro.
        modelBuilder.Entity<Appointment>().HasQueryFilter(
            a => InSystemScope || (CurrentOrganizationId != null && a.OrganizationId == CurrentOrganizationId));

        modelBuilder.Entity<AppointmentServiceItem>().HasQueryFilter(
            i => InSystemScope || (CurrentOrganizationId != null && i.OrganizationId == CurrentOrganizationId));

        modelBuilder.Entity<WaitingList>().HasQueryFilter(
            w => InSystemScope || (CurrentOrganizationId != null && w.OrganizationId == CurrentOrganizationId));

        // Recordatorios (RA-869d7f5wx). Envíos y tokens llevan su propio
        // OrganizationId para filtrar sin JOIN con Appointments (RA-869f17myx).
        modelBuilder.Entity<MessageTemplate>().HasQueryFilter(
            m => InSystemScope || (CurrentOrganizationId != null && m.OrganizationId == CurrentOrganizationId));

        modelBuilder.Entity<ReminderConfiguration>().HasQueryFilter(
            r => InSystemScope || (CurrentOrganizationId != null && r.OrganizationId == CurrentOrganizationId));

        modelBuilder.Entity<ReminderLog>().HasQueryFilter(
            l => InSystemScope || (CurrentOrganizationId != null && l.OrganizationId == CurrentOrganizationId));

        modelBuilder.Entity<ConfirmationToken>().HasQueryFilter(
            c => InSystemScope || (CurrentOrganizationId != null && c.OrganizationId == CurrentOrganizationId));

        // Configuración del centro (RA-869f74u7y).
        modelBuilder.Entity<OrganizationSettings>().HasQueryFilter(
            s => InSystemScope || (CurrentOrganizationId != null && s.OrganizationId == CurrentOrganizationId));

        // WhatsApp del centro (H-51).
        modelBuilder.Entity<OrganizationWhatsAppSettings>().HasQueryFilter(
            s => InSystemScope || (CurrentOrganizationId != null && s.OrganizationId == CurrentOrganizationId));

        // AspNetUsers: las búsquedas de Identity (FindByEmailAsync, FindByIdAsync,
        // FindByLoginAsync…) quedan acotadas a la organización de la petición.
        // No rompe el login: TenantMiddleware resuelve el tenant ANTES en todas
        // las rutas /api, auth incluida. También es lo que hace la unicidad de
        // email y usuario POR ORGANIZACIÓN (RA-869f1xc0u): el validador de
        // Identity busca el email a través de este filtro, y los índices únicos
        // (OrganizationId, NormalizedEmail/NormalizedUserName) lo respaldan.
        //
        // Sin tenant resuelto no encuentra a nadie (869f6r5vy). En el ámbito de
        // sistema ve todas las organizaciones, y el mismo email puede estar en
        // dos: FindByEmailAsync fallaría por ambigüedad. Un camino así debe fijar
        // antes la organización en ICurrentOrganizationService.
        modelBuilder.Entity<User>().HasQueryFilter(
            u => InSystemScope || (CurrentOrganizationId != null && u.OrganizationId == CurrentOrganizationId));

        // AspNetUserLogins lleva su propia organización (RA-869f1xc0u): el mismo
        // sujeto de Google o Apple puede estar vinculado en varios centros, y
        // FindByLoginAsync busca el vínculo por proveedor y sujeto antes de
        // conocer al usuario. Sin este filtro encontraría varios.
        //
        // Claims y tokens de Identity no llevan filtro: no tienen OrganizationId
        // y el store siempre los consulta por el UserId de un usuario ya resuelto
        // a través del filtro de AspNetUsers.
        modelBuilder.Entity<UserLogin>().HasQueryFilter(
            l => InSystemScope || (CurrentOrganizationId != null && l.OrganizationId == CurrentOrganizationId));

        // RefreshToken no tiene OrganizationId propio: pertenece a la
        // organización de su usuario. Sin este filtro, un refresh token de la
        // organización A se canjeaba en el contexto de la B.
        modelBuilder.Entity<RefreshToken>().HasQueryFilter(
            rt => InSystemScope || (CurrentOrganizationId != null && rt.User.OrganizationId == CurrentOrganizationId));
    }
}
