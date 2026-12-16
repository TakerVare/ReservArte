using Microsoft.EntityFrameworkCore;
using ReservArte.Domain.Common;
using ReservArte.Domain.Entities;
using ReservArte.Domain.Interfaces;

namespace ReservArte.Infrastructure.Persistence.Repositories;

/// <summary>Recordatorios del centro actual (RA-869d7f5zq).</summary>
public class ReminderRepository : IReminderRepository
{
    private const int MaxPageSize = 100;

    private readonly AppDbContext _context;
    private readonly ICurrentOrganizationService _currentOrganization;

    public ReminderRepository(AppDbContext context, ICurrentOrganizationService currentOrganization)
    {
        _context = context;
        _currentOrganization = currentOrganization;
    }

    public async Task<IReadOnlyList<ReminderConfiguration>> GetActiveConfigurationsAsync(
        CancellationToken cancellationToken = default) =>
        await Configurations().AsNoTracking()
            .Where(r => r.IsActive)
            .OrderBy(r => r.ReminderOrder)
            .ToListAsync(cancellationToken);

    public Task<ReminderConfiguration?> GetConfigurationAsync(
        int id, CancellationToken cancellationToken = default) =>
        Configurations().AsNoTracking()
            .Include(r => r.MessageTemplate)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ReminderConfiguration>> GetConfigurationsAsync(
        CancellationToken ct = default) =>
        await Configurations().AsNoTracking()
            .Include(r => r.MessageTemplate)
            .OrderBy(r => r.ReminderOrder)
            .ToListAsync(ct);

    public Task<ReminderConfiguration?> GetConfigurationForUpdateAsync(int id, CancellationToken ct = default) =>
        Configurations().Include(r => r.MessageTemplate).FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<IReadOnlyList<ReminderLog>> GetLogsForAppointmentAsync(
        int appointmentId, CancellationToken cancellationToken = default) =>
        await Logs().Where(l => l.AppointmentId == appointmentId).ToListAsync(cancellationToken);

    public Task<ReminderLog?> GetLogAsync(
        int appointmentId, int reminderConfigurationId, string channel, CancellationToken cancellationToken = default) =>
        Logs().FirstOrDefaultAsync(
            l => l.AppointmentId == appointmentId
                && l.ReminderConfigurationId == reminderConfigurationId
                && l.Channel == channel,
            cancellationToken);

    public async Task<PagedResult<ReminderLog>> GetLogsPageAsync(
        string? status, string? channel, DateTime? fromUtc, DateTime? toUtc,
        int page, int pageSize, CancellationToken ct = default)
    {
        var query = Logs();

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(l => l.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(channel))
        {
            query = query.Where(l => l.Channel == channel);
        }

        // Rango semiabierto [fromUtc, toUtc): incluye el inicio y excluye el fin.
        if (fromUtc is { } from)
        {
            query = query.Where(l => l.CreatedAt >= from);
        }

        if (toUtc is { } to)
        {
            query = query.Where(l => l.CreatedAt < to);
        }

        // Se cuenta antes de paginar: el total es el del filtro, no el de la página.
        var totalCount = await query.CountAsync(ct);

        page = page < 1 ? 1 : page;
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var items = await query
            .OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Include(l => l.Appointment)
            .ThenInclude(a => a.Customer)
            .AsNoTracking()
            .ToListAsync(ct);

        return new PagedResult<ReminderLog>
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
        };
    }

    public void AddLog(ReminderLog log)
    {
        log.OrganizationId = _currentOrganization.OrganizationId
            ?? throw new InvalidOperationException("No se puede registrar un aviso sin organización resuelta.");

        _context.ReminderLogs.Add(log);
    }

    public void AddConfirmationToken(ConfirmationToken token)
    {
        token.OrganizationId = _currentOrganization.OrganizationId
            ?? throw new InvalidOperationException("No se puede registrar un token de confirmación sin organización resuelta.");

        _context.ConfirmationTokens.Add(token);
    }

    public void RemoveLog(ReminderLog log) => _context.ReminderLogs.Remove(log);

    public Task<ConfirmationToken?> FindConfirmationTokenAsync(string tokenHash, CancellationToken ct = default) =>
        Tokens().Include(t => t.Appointment)
            .FirstOrDefaultAsync(t => t.Token == tokenHash, ct);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _context.SaveChangesAsync(cancellationToken);

    // Segunda barrera además del query filter: sin tenant, ninguna fila.
    private IQueryable<ReminderConfiguration> Configurations() =>
        _currentOrganization.OrganizationId is { } organizationId
            ? _context.ReminderConfigurations.Where(r => r.OrganizationId == organizationId)
            : _context.ReminderConfigurations.Where(_ => false);

    private IQueryable<ReminderLog> Logs() =>
        _currentOrganization.OrganizationId is { } organizationId
            ? _context.ReminderLogs.Where(l => l.OrganizationId == organizationId)
            : _context.ReminderLogs.Where(_ => false);

    private IQueryable<ConfirmationToken> Tokens() =>
        _currentOrganization.OrganizationId is { } organizationId
            ? _context.ConfirmationTokens.Where(t => t.OrganizationId == organizationId)
            : _context.ConfirmationTokens.Where(_ => false);
}
