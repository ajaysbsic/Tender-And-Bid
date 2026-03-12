using Microsoft.EntityFrameworkCore;
using TABMS.API.Shared.Models;
using System.Linq.Expressions;

namespace TABMS.API.Infrastructure.Persistence.Repositories;

/// <summary>
/// Generic repository base class for all entities.
/// Provides common CRUD operations and query building.
/// </summary>
public interface IRepository<T> where T : BaseEntity
{
    // Queries
    Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<List<T>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<List<T>> FindAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default);
    Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default);
    Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken cancellationToken = default);
    Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default);
    
    // Commands
    Task<T> AddAsync(T entity, CancellationToken cancellationToken = default);
    Task AddRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default);
    Task<T> UpdateAsync(T entity, CancellationToken cancellationToken = default);
    Task RemoveAsync(T entity, CancellationToken cancellationToken = default);
    Task RemoveRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default);
    
    // Persistence
    Task SaveAsync(CancellationToken cancellationToken = default);
    IQueryable<T> GetQueryable();
    Task<(int Total, List<T> Items)> PaginateAsync(
        IQueryable<T> query,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Generic repository implementation with soft delete support.
/// </summary>
public class Repository<T> : IRepository<T> where T : BaseEntity
{
    protected readonly TabmsDbContext _context;
    protected readonly DbSet<T> _dbSet;
    protected readonly ILogger<Repository<T>> _logger;

    public Repository(TabmsDbContext context, ILogger<Repository<T>> logger)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _dbSet = context.Set<T>();
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public virtual async Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting {EntityName} with Id: {Id}", typeof(T).Name, id);
        return await _dbSet.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    public virtual async Task<List<T>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting all {EntityName}", typeof(T).Name);
        return await _dbSet.Where(e => !e.IsDeleted).ToListAsync(cancellationToken);
    }

    public virtual async Task<List<T>> FindAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Finding {EntityName} with predicate", typeof(T).Name);
        return await _dbSet
            .Where(e => !e.IsDeleted)
            .Where(predicate)
            .ToListAsync(cancellationToken);
    }

    public virtual async Task<T?> FirstOrDefaultAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting first {EntityName} with predicate", typeof(T).Name);
        return await _dbSet
            .Where(e => !e.IsDeleted)
            .FirstOrDefaultAsync(predicate, cancellationToken);
    }

    public virtual async Task<int> CountAsync(
        Expression<Func<T, bool>>? predicate = null,
        CancellationToken cancellationToken = default)
    {
        var query = _dbSet.Where(e => !e.IsDeleted);
        if (predicate != null)
            query = query.Where(predicate);
        
        return await query.CountAsync(cancellationToken);
    }

    public virtual async Task<bool> AnyAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(e => !e.IsDeleted)
            .AnyAsync(predicate, cancellationToken);
    }

    public virtual async Task<T> AddAsync(T entity, CancellationToken cancellationToken = default)
    {
        if (entity == null)
            throw new ArgumentNullException(nameof(entity));

        _logger.LogDebug("Adding {EntityName} with Id: {Id}", typeof(T).Name, entity.Id);
        await _dbSet.AddAsync(entity, cancellationToken);
        return entity;
    }

    public virtual async Task AddRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        if (entities == null)
            throw new ArgumentNullException(nameof(entities));

        var entityList = entities.ToList();
        _logger.LogDebug("Adding {Count} {EntityName} entities", entityList.Count, typeof(T).Name);
        await _dbSet.AddRangeAsync(entityList, cancellationToken);
    }

    public virtual async Task<T> UpdateAsync(T entity, CancellationToken cancellationToken = default)
    {
        if (entity == null)
            throw new ArgumentNullException(nameof(entity));

        _logger.LogDebug("Updating {EntityName} with Id: {Id}", typeof(T).Name, entity.Id);
        _dbSet.Update(entity);
        return await Task.FromResult(entity);
    }

    public virtual async Task RemoveAsync(T entity, CancellationToken cancellationToken = default)
    {
        if (entity == null)
            throw new ArgumentNullException(nameof(entity));

        _logger.LogDebug("Removing {EntityName} with Id: {Id}", typeof(T).Name, entity.Id);
        _dbSet.Remove(entity);
        await Task.CompletedTask;
    }

    public virtual async Task RemoveRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        if (entities == null)
            throw new ArgumentNullException(nameof(entities));

        var entityList = entities.ToList();
        _logger.LogDebug("Removing {Count} {EntityName} entities", entityList.Count, typeof(T).Name);
        _dbSet.RemoveRange(entityList);
        await Task.CompletedTask;
    }

    public virtual async Task SaveAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Saving changes to {EntityName}", typeof(T).Name);
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogError(ex, "Concurrency error when saving {EntityName}", typeof(T).Name);
            throw;
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Database error when saving {EntityName}", typeof(T).Name);
            throw;
        }
    }

    public virtual IQueryable<T> GetQueryable()
    {
        return _dbSet.Where(e => !e.IsDeleted).AsQueryable();
    }

    /// <summary>
    /// Pagination helper.
    /// </summary>
    public async Task<(int Total, List<T> Items)> PaginateAsync(
        IQueryable<T> query,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (total, items);
    }
}

/// <summary>
/// Generic repository for multi-tenant entities.
/// Automatically enforces TenantId filtering.
/// </summary>
public class TenantRepository<T> : Repository<T> where T : TenantEntity
{
    protected readonly string _currentTenantId;

    public TenantRepository(
        TabmsDbContext context,
        IHttpContextAccessor httpContextAccessor,
        ILogger<TenantRepository<T>> logger) : base(context, logger)
    {
        // Try JWT claim first, then fall back to X-Tenant-Id header
        _currentTenantId = httpContextAccessor?.HttpContext?.User?.FindFirst("TenantId")?.Value
            ?? httpContextAccessor?.HttpContext?.Request?.Headers["X-Tenant-Id"].FirstOrDefault()
            ?? throw new InvalidOperationException("TenantId claim not found");
    }

    public override async Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbSet.FirstOrDefaultAsync(
            e => e.Id == id && e.TenantId == _currentTenantId,
            cancellationToken);
    }

    public override async Task<List<T>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(e => e.TenantId == _currentTenantId && !e.IsDeleted)
            .ToListAsync(cancellationToken);
    }

    public override async Task<List<T>> FindAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(e => e.TenantId == _currentTenantId && !e.IsDeleted)
            .Where(predicate)
            .ToListAsync(cancellationToken);
    }

    public override IQueryable<T> GetQueryable()
    {
        return _dbSet
            .Where(e => e.TenantId == _currentTenantId && !e.IsDeleted)
            .AsQueryable();
    }
}
