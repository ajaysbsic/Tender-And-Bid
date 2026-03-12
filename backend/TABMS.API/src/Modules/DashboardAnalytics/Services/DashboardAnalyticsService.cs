namespace TABMS.API.Modules.DashboardAnalytics.Services;

using AutoMapper;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Models;

public interface IDashboardAnalyticsService
{
    Task<DashboardSummaryDto> GetSummaryAsync(int recentLimit = 10, CancellationToken cancellationToken = default);
    Task<List<TenderProgressDto>> GetRecentTendersAsync(int limit = 10, CancellationToken cancellationToken = default);
    Task<List<TenderProgressDto>> GetPipelineAsync(string? stage = null, CancellationToken cancellationToken = default);
}

public class DashboardAnalyticsService : IDashboardAnalyticsService
{
    private readonly TabmsDbContext _dbContext;
    private readonly IMapper _mapper;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public DashboardAnalyticsService(TabmsDbContext dbContext, IMapper mapper, IHttpContextAccessor httpContextAccessor)
    {
        _dbContext = dbContext;
        _mapper = mapper;
        _httpContextAccessor = httpContextAccessor;
    }

    private string GetCurrentTenantId()
    {
        return _httpContextAccessor?.HttpContext?.User?.FindFirst("TenantId")?.Value ?? "";
    }

    public async Task<DashboardSummaryDto> GetSummaryAsync(int recentLimit = 10, CancellationToken cancellationToken = default)
    {
        var tenantId = GetCurrentTenantId();
        var tendersQuery = _dbContext.Tenders
            .Where(t => t.TenantId == tenantId && !t.IsDeleted)
            .Include(t => t.Documents)
            .Include(t => t.ComplianceAssessments)
            .Include(t => t.CostSheets)
            .Include(t => t.RiskAssessments)
            .Include(t => t.BidDecisions);

        var tenders = await tendersQuery
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(cancellationToken);

        var totalTenders = tenders.Count;
        var activeTenders = tenders.Count(t => t.Status is "New" or "Analyzing" or "Under Review" or "Draft");
        var plannedBids = tenders.Count(t => t.BidDecisions != null && t.BidDecisions.Any(b => b.Recommendation == "Bid"));

        var winProbabilities = tenders
            .SelectMany(t => t.BidDecisions ?? new List<BidDecision>())
            .Select(b => b.WinProbability)
            .ToList();

        var averageWinProbability = winProbabilities.Count == 0 ? 0 : (decimal)winProbabilities.Average() * 100;

        var totalBidValue = tenders
            .SelectMany(t => t.CostSheets ?? new List<CostSheet>())
            .Sum(c => c.ProposedBidPrice);

        var recentTenders = tenders
            .Take(Math.Clamp(recentLimit, 1, 100))
            .Select(t => _mapper.Map<TenderProgressDto>(t))
            .ToList();

        return new DashboardSummaryDto
        {
            TotalTenders = totalTenders,
            ActiveTenders = activeTenders,
            PlannedBids = plannedBids,
            AverageWinProbability = decimal.Round(averageWinProbability, 2),
            TotalBidValue = decimal.Round(totalBidValue, 2),
            RecentTenders = recentTenders
        };
    }

    public async Task<List<TenderProgressDto>> GetRecentTendersAsync(int limit = 10, CancellationToken cancellationToken = default)
    {
        var tenantId = GetCurrentTenantId();
        var tenders = await _dbContext.Tenders
            .Where(t => t.TenantId == tenantId && !t.IsDeleted)
            .Include(t => t.Documents)
            .Include(t => t.ComplianceAssessments)
            .Include(t => t.CostSheets)
            .Include(t => t.RiskAssessments)
            .Include(t => t.BidDecisions)
            .OrderByDescending(t => t.UpdatedAt ?? t.CreatedAt)
            .Take(Math.Clamp(limit, 1, 100))
            .ToListAsync(cancellationToken);

        return tenders.Select(t => _mapper.Map<TenderProgressDto>(t)).ToList();
    }

    public async Task<List<TenderProgressDto>> GetPipelineAsync(string? stage = null, CancellationToken cancellationToken = default)
    {
        var tenantId = GetCurrentTenantId();
        var tenders = await _dbContext.Tenders
            .Where(t => t.TenantId == tenantId && !t.IsDeleted)
            .Include(t => t.Documents)
            .Include(t => t.ComplianceAssessments)
            .Include(t => t.CostSheets)
            .Include(t => t.RiskAssessments)
            .Include(t => t.BidDecisions)
            .OrderBy(t => t.TenderDeadline)
            .ToListAsync(cancellationToken);

        var progress = tenders.Select(t => _mapper.Map<TenderProgressDto>(t));

        if (!string.IsNullOrWhiteSpace(stage))
        {
            progress = progress.Where(p => p.CurrentStage.Equals(stage, StringComparison.OrdinalIgnoreCase));
        }

        return progress.ToList();
    }
}
