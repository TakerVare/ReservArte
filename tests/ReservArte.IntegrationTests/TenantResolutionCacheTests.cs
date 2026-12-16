using System.Data.Common;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ReservArte.API.Middleware;
using ReservArte.API.Options;
using ReservArte.Domain.Entities;
using ReservArte.Domain.Interfaces;
using ReservArte.Infrastructure.Persistence;
using ReservArte.IntegrationTests.Infrastructure;
using ReservArte.Shared.Api;
using Serilog;

namespace ReservArte.IntegrationTests;

/// <summary>
/// Caché de la resolución de tenant (TenantMiddleware) contra PostgreSQL real: cuenta las
/// consultas a Organizations con un interceptor y adelanta el reloj de la caché para
/// comprobar la expiración sin esperar.
/// </summary>
[Collection(ApiCollection.Name)]
public class TenantResolutionCacheTests(ApiFactory factory)
{
    [Fact]
    public async Task Dos_peticiones_con_la_misma_cabecera_hacen_una_sola_consulta_a_Organizations()
    {
        var harness = new Harness(factory);

        (await harness.SendAsync(TestData.OrgA)).Resolved.Should().BeTrue();
        (await harness.SendAsync(TestData.OrgA)).Resolved.Should().BeTrue();

        harness.Counter.OrganizationQueries.Should().Be(1);
    }

    [Fact]
    public async Task Una_organizacion_inexistente_tambien_se_cachea()
    {
        var harness = new Harness(factory);
        var unknown = Guid.NewGuid();

        (await harness.SendAsync(unknown)).StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        (await harness.SendAsync(unknown)).StatusCode.Should().Be(StatusCodes.Status400BadRequest);

        harness.Counter.OrganizationQueries.Should().Be(1);
    }

    [Fact]
    public async Task Una_organizacion_desactivada_deja_de_resolverse_tras_expirar_la_cache()
    {
        var organizationId = await factory.CreateOrganizationAsync();
        var harness = new Harness(factory);

        (await harness.SendAsync(organizationId)).Resolved.Should().BeTrue();

        await using (var scope = factory.CreateTenantScope(organizationId))
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var organization = await db.Organizations.SingleAsync(o => o.Id == organizationId);
            organization.IsActive = false;
            await db.SaveChangesAsync();
        }

        // Dentro de la ventana, la caché sigue sirviendo la resolución anterior.
        harness.Clock.Advance(TenantMiddleware.FoundCacheDuration - TimeSpan.FromSeconds(1));
        (await harness.SendAsync(organizationId)).Resolved.Should().BeTrue();

        harness.Clock.Advance(TimeSpan.FromSeconds(2));
        var expired = await harness.SendAsync(organizationId);

        expired.Resolved.Should().BeFalse();
        expired.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        harness.Counter.OrganizationQueries.Should().Be(2);
    }

    private sealed record Outcome(bool Resolved, int StatusCode);

    /// <summary>Middleware real con caché de reloj manual y un contexto que cuenta consultas.</summary>
    private sealed class Harness
    {
        private readonly TenantMiddleware _middleware;
        private readonly DbContextOptions<AppDbContext> _dbOptions;

        public Harness(ApiFactory factory)
        {
            Counter = new QueryCounter();
            Clock = new ManualClock();

            var connection = factory.Services.GetRequiredService<IConfiguration>()
                .GetConnectionString("DefaultConnection");
            _dbOptions = new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(connection)
                .AddInterceptors(Counter)
                .Options;

            var options = Options.Create(new MultiTenantOptions
            {
                ResolutionStrategy = MultiTenantOptions.StrategyHeader,
                HeaderName = "X-Organization-Id",
            });

            _middleware = new TenantMiddleware(
                _ => Task.CompletedTask,
                NullLogger<TenantMiddleware>.Instance,
                options,
                new MemoryCache(new MemoryCacheOptions { Clock = Clock }));
        }

        public QueryCounter Counter { get; }

        public ManualClock Clock { get; }

        public async Task<Outcome> SendAsync(Guid organizationId)
        {
            var current = new CurrentOrganizationHolder();
            await using var db = new AppDbContext(_dbOptions, current);

            var context = new DefaultHttpContext();
            context.Request.Path = "/api/v1/customers";
            context.Request.Headers["X-Organization-Id"] = organizationId.ToString();
            context.Response.Body = new MemoryStream();
            context.RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider();

            await _middleware.InvokeAsync(context, db, current, new NoopDiagnosticContext());

            return new Outcome(current.OrganizationId == organizationId, context.Response.StatusCode);
        }
    }

    private sealed class CurrentOrganizationHolder : ICurrentOrganizationService
    {
        public Guid? OrganizationId { get; private set; }

        public bool IsResolved => OrganizationId is not null;

        public void SetOrganization(Guid organizationId) => OrganizationId = organizationId;
    }

    private sealed class NoopDiagnosticContext : IDiagnosticContext
    {
        public void Set(string propertyName, object? value, bool destructureObjects = false)
        {
        }

        public void SetException(Exception exception)
        {
        }
    }

    private sealed class ManualClock : Microsoft.Extensions.Internal.ISystemClock
    {
        public DateTimeOffset UtcNow { get; private set; } = DateTimeOffset.UtcNow;

        public void Advance(TimeSpan by) => UtcNow += by;
    }

    private sealed class QueryCounter : DbCommandInterceptor
    {
        private int _count;

        public int OrganizationQueries => _count;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("\"Organizations\"", StringComparison.Ordinal))
            {
                Interlocked.Increment(ref _count);
            }

            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
