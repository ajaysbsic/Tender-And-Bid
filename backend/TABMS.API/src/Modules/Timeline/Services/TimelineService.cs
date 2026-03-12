namespace TABMS.API.Modules.Timeline.Services;

using Microsoft.EntityFrameworkCore;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Shared.DTOs;
using TimelineEntity = TABMS.API.Shared.Models.Timeline;

public interface ITimelineService
{
    Task<TimelineMilestoneDto> CreateAsync(CreateTimelineMilestoneRequest request, string tenantId, string userId, CancellationToken cancellationToken = default);
    Task<List<TimelineMilestoneDto>> GetByTenderAsync(Guid tenderId, CancellationToken cancellationToken = default);
    Task<TimelineMilestoneDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<TimelineMilestoneDto?> UpdateAsync(Guid id, UpdateTimelineMilestoneRequest request, string userId, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(Guid id, string userId, CancellationToken cancellationToken = default);
}

public class TimelineService : ITimelineService
{
    private readonly TabmsDbContext _dbContext;
    private readonly ILogger<TimelineService> _logger;

    public TimelineService(TabmsDbContext dbContext, ILogger<TimelineService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<TimelineMilestoneDto> CreateAsync(CreateTimelineMilestoneRequest request, string tenantId, string userId, CancellationToken cancellationToken = default)
    {
        var tenderExists = await _dbContext.Tenders.AnyAsync(t => t.Id == request.TenderId && !t.IsDeleted, cancellationToken);
        if (!tenderExists)
        {
            throw new InvalidOperationException($"Tender {request.TenderId} not found");
        }

        var milestone = new TimelineEntity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            TenderId = request.TenderId,
            Milestone = request.Milestone,
            ScheduledDate = request.ScheduledDate,
            Status = "Pending",
            CreatedAt = DateTime.UtcNow,
            CreatedBy = userId
        };

        await _dbContext.Timelines.AddAsync(milestone, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Timeline milestone created. TenderId={TenderId}, MilestoneId={MilestoneId}", request.TenderId, milestone.Id);
        return ToDto(milestone);
    }

    public async Task<List<TimelineMilestoneDto>> GetByTenderAsync(Guid tenderId, CancellationToken cancellationToken = default)
    {
        await EnsureDefaultMilestonesAsync(tenderId, cancellationToken);

        var milestones = await _dbContext.Timelines
            .Where(t => t.TenderId == tenderId && !t.IsDeleted)
            .OrderBy(t => t.ScheduledDate)
            .ToListAsync(cancellationToken);

        return milestones.Select(ToDto).ToList();
    }

    public async Task<TimelineMilestoneDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var milestone = await _dbContext.Timelines.FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted, cancellationToken);
        return milestone == null ? null : ToDto(milestone);
    }

    public async Task<TimelineMilestoneDto?> UpdateAsync(Guid id, UpdateTimelineMilestoneRequest request, string userId, CancellationToken cancellationToken = default)
    {
        var milestone = await _dbContext.Timelines.FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted, cancellationToken);
        if (milestone == null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(request.Milestone))
        {
            milestone.Milestone = request.Milestone;
        }

        if (request.ScheduledDate.HasValue)
        {
            milestone.ScheduledDate = request.ScheduledDate.Value;
        }

        if (request.ActualDate.HasValue)
        {
            milestone.ActualDate = request.ActualDate.Value;
        }

        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            milestone.Status = request.Status;
        }
        else if (milestone.ActualDate.HasValue && milestone.Status == "Pending")
        {
            milestone.Status = "Completed";
        }

        milestone.UpdatedAt = DateTime.UtcNow;
        milestone.UpdatedBy = userId;

        await _dbContext.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Timeline milestone updated. MilestoneId={MilestoneId}", id);

        return ToDto(milestone);
    }

    public async Task<bool> DeleteAsync(Guid id, string userId, CancellationToken cancellationToken = default)
    {
        var milestone = await _dbContext.Timelines.FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted, cancellationToken);
        if (milestone == null)
        {
            return false;
        }

        milestone.IsDeleted = true;
        milestone.DeletedAt = DateTime.UtcNow;
        milestone.UpdatedAt = DateTime.UtcNow;
        milestone.UpdatedBy = userId;

        await _dbContext.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Timeline milestone deleted. MilestoneId={MilestoneId}", id);

        return true;
    }

    private static TimelineMilestoneDto ToDto(TimelineEntity entity)
    {
        return new TimelineMilestoneDto
        {
            Id = entity.Id,
            TenderId = entity.TenderId,
            Milestone = entity.Milestone,
            ScheduledDate = entity.ScheduledDate,
            ActualDate = entity.ActualDate,
            Status = entity.Status,
            DaysToDeadline = (int)(entity.ScheduledDate - DateTime.UtcNow).TotalDays,
            CreatedAt = entity.CreatedAt,
            UpdatedAt = entity.UpdatedAt,
            CreatedBy = entity.CreatedBy
        };
    }

    private async Task EnsureDefaultMilestonesAsync(Guid tenderId, CancellationToken cancellationToken)
    {
        var hasMilestones = await _dbContext.Timelines
            .AnyAsync(t => t.TenderId == tenderId && !t.IsDeleted, cancellationToken);

        if (hasMilestones)
        {
            return;
        }

        var tender = await _dbContext.Tenders
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == tenderId && !t.IsDeleted, cancellationToken);

        if (tender == null)
        {
            return;
        }

        var now = DateTime.UtcNow;
        var kickoffDate = now.Date.AddDays(1);
        var parsingDate = now.Date.AddDays(2);
        var reviewDate = tender.TenderDeadline.Date.AddDays(-14);

        if (reviewDate <= parsingDate)
        {
            reviewDate = parsingDate.AddDays(1);
        }

        var submissionDate = tender.TenderDeadline.Date;
        if (submissionDate <= reviewDate)
        {
            submissionDate = reviewDate.AddDays(1);
        }

        var defaults = new[]
        {
            new TimelineEntity
            {
                Id = Guid.NewGuid(),
                TenantId = tender.TenantId,
                TenderId = tender.Id,
                Milestone = "Kickoff & Planning",
                ScheduledDate = kickoffDate,
                Status = "Pending",
                CreatedAt = now,
                CreatedBy = "system"
            },
            new TimelineEntity
            {
                Id = Guid.NewGuid(),
                TenantId = tender.TenantId,
                TenderId = tender.Id,
                Milestone = "Document Parsing Completed",
                ScheduledDate = parsingDate,
                Status = "Pending",
                CreatedAt = now,
                CreatedBy = "system"
            },
            new TimelineEntity
            {
                Id = Guid.NewGuid(),
                TenantId = tender.TenantId,
                TenderId = tender.Id,
                Milestone = "Compliance / Risk / Cost Review",
                ScheduledDate = reviewDate,
                Status = "Pending",
                CreatedAt = now,
                CreatedBy = "system"
            },
            new TimelineEntity
            {
                Id = Guid.NewGuid(),
                TenantId = tender.TenantId,
                TenderId = tender.Id,
                Milestone = "Bid Submission",
                ScheduledDate = submissionDate,
                Status = "Pending",
                CreatedAt = now,
                CreatedBy = "system"
            }
        };

        await _dbContext.Timelines.AddRangeAsync(defaults, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Seeded default timeline milestones for TenderId={TenderId}", tenderId);
    }
}
