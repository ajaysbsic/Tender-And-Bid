namespace TABMS.API.Modules.CostEstimation.Services;

using Microsoft.EntityFrameworkCore;
using TABMS.API.DomainEvents;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Models;

public interface ICostEstimationService
{
    Task<CostSheetDto> EstimateAsync(EstimateCostRequest request, string tenantId, string userId, CancellationToken cancellationToken = default);
    Task<CostSheetDto?> GetLatestByTenderAsync(Guid tenderId, CancellationToken cancellationToken = default);
}

public class CostEstimationService : ICostEstimationService
{
    private readonly TabmsDbContext _dbContext;
    private readonly IDomainEventPublisher _eventPublisher;
    private readonly ILogger<CostEstimationService> _logger;

    public CostEstimationService(
        TabmsDbContext dbContext,
        IDomainEventPublisher eventPublisher,
        ILogger<CostEstimationService> logger)
    {
        _dbContext = dbContext;
        _eventPublisher = eventPublisher;
        _logger = logger;
    }

    public async Task<CostSheetDto> EstimateAsync(EstimateCostRequest request, string tenantId, string userId, CancellationToken cancellationToken = default)
    {
        var tender = await _dbContext.Tenders
            .Include(t => t.Documents)
            .Include(t => t.ComplianceAssessments!)
            .Include(t => t.RiskAssessments!)
            .FirstOrDefaultAsync(t => t.Id == request.TenderId && !t.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Tender {request.TenderId} not found");

        var latestRisk = tender.RiskAssessments?.OrderByDescending(r => r.CompletedAt ?? DateTime.MinValue).FirstOrDefault();
        var latestCompliance = tender.ComplianceAssessments?.OrderByDescending(c => c.CompletedAt ?? DateTime.MinValue).FirstOrDefault();

        var baseCost = tender.EstimatedBudget ?? 0;
        if (baseCost <= 0)
        {
            baseCost = 100000 + (tender.Documents.Count * 15000);
        }

        var riskBufferPct = latestRisk == null
            ? 0.05m
            : latestRisk.OverallRiskScore >= 75 ? 0.20m
            : latestRisk.OverallRiskScore >= 55 ? 0.12m
            : latestRisk.OverallRiskScore >= 30 ? 0.07m
            : 0.03m;

        var complianceBufferPct = latestCompliance == null
            ? 0.02m
            : latestCompliance.DeviationCount >= 5 ? 0.10m
            : latestCompliance.DeviationCount >= 2 ? 0.05m
            : 0.01m;

        var strategy = string.IsNullOrWhiteSpace(request.PricingStrategy) ? "Standard" : request.PricingStrategy;
        var strategyMultiplier = GetStrategyMultiplier(strategy);

        var projectCost = baseCost * (1 + riskBufferPct + complianceBufferPct);
        var marginPercentage = request.MarginPercentage ?? GetDefaultMargin(strategy);
        var proposedBidPrice = projectCost * (1 + (marginPercentage / 100m)) * strategyMultiplier;
        var proposedMargin = proposedBidPrice - projectCost;

        var sheet = await _dbContext.CostSheets
            .Include(c => c.Breakdowns)
            .FirstOrDefaultAsync(c => c.TenderId == request.TenderId && !c.IsDeleted, cancellationToken);

        if (sheet == null)
        {
            sheet = new CostSheet
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                TenderId = request.TenderId,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId,
                Breakdowns = new List<CostBreakdown>()
            };

            await _dbContext.CostSheets.AddAsync(sheet, cancellationToken);
        }
        else
        {
            var existingBreakdowns = sheet.Breakdowns?.ToList() ?? new List<CostBreakdown>();
            if (existingBreakdowns.Count > 0)
            {
                _dbContext.CostBreakdowns.RemoveRange(existingBreakdowns);
            }

            sheet.Breakdowns = new List<CostBreakdown>();
            sheet.UpdatedAt = DateTime.UtcNow;
            sheet.UpdatedBy = userId;
        }

        sheet.ProjectCost = decimal.Round(projectCost, 2);
        sheet.ProposedBidPrice = decimal.Round(proposedBidPrice, 2);
        sheet.ProposedMargin = decimal.Round(proposedMargin, 2);
        sheet.MarginPercentage = (double)marginPercentage;
        sheet.PricingStrategy = strategy;
        sheet.CompletedAt = DateTime.UtcNow;

        var breakdowns = BuildBreakdowns(sheet.ProjectCost, riskBufferPct, complianceBufferPct, tenantId, sheet.Id, userId);
        foreach (var breakdown in breakdowns)
        {
            sheet.Breakdowns!.Add(breakdown);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _eventPublisher.PublishAsync(new CostEstimationCompletedEvent
        {
            TenantId = tenantId,
            CostSheetId = sheet.Id,
            TenderId = sheet.TenderId,
            TotalCost = sheet.ProjectCost,
            ProposedMargin = sheet.ProposedMargin
        }, cancellationToken);

        _logger.LogInformation("Cost estimation completed. TenderId={TenderId}, ProjectCost={ProjectCost}, Bid={Bid}",
            sheet.TenderId, sheet.ProjectCost, sheet.ProposedBidPrice);

        return ToDto(sheet);
    }

    public async Task<CostSheetDto?> GetLatestByTenderAsync(Guid tenderId, CancellationToken cancellationToken = default)
    {
        var sheet = await _dbContext.CostSheets
            .Include(c => c.Breakdowns)
            .FirstOrDefaultAsync(c => c.TenderId == tenderId && !c.IsDeleted, cancellationToken);

        return sheet == null ? null : ToDto(sheet);
    }

    private static decimal GetStrategyMultiplier(string strategy)
    {
        return strategy.ToLowerInvariant() switch
        {
            "aggressive" => 0.95m,
            "premium" => 1.10m,
            "cost-plus" => 1.03m,
            _ => 1.0m
        };
    }

    private static decimal GetDefaultMargin(string strategy)
    {
        return strategy.ToLowerInvariant() switch
        {
            "aggressive" => 8m,
            "premium" => 18m,
            "cost-plus" => 12m,
            _ => 10m
        };
    }

    private static List<CostBreakdown> BuildBreakdowns(decimal projectCost, decimal riskBufferPct, decimal complianceBufferPct, string tenantId, Guid costSheetId, string userId)
    {
        var materials = projectCost * 0.50m;
        var labor = projectCost * 0.25m;
        var logistics = projectCost * 0.10m;
        var overhead = projectCost * 0.10m;
        var contingency = projectCost * (riskBufferPct + complianceBufferPct) * 0.50m;

        var breakdowns = new List<CostBreakdown>
        {
            CreateCostBreakdown("Materials", materials, projectCost, "Core material and components", tenantId, costSheetId, userId),
            CreateCostBreakdown("Labor", labor, projectCost, "Engineering and execution effort", tenantId, costSheetId, userId),
            CreateCostBreakdown("Logistics", logistics, projectCost, "Freight, handling, and delivery", tenantId, costSheetId, userId),
            CreateCostBreakdown("Overhead", overhead, projectCost, "Indirect operational allocation", tenantId, costSheetId, userId),
            CreateCostBreakdown("Contingency", contingency, projectCost, "Risk and compliance contingency reserve", tenantId, costSheetId, userId)
        };

        return breakdowns;
    }

    private static CostBreakdown CreateCostBreakdown(string category, decimal amount, decimal totalCost, string justification, string tenantId, Guid costSheetId, string userId)
    {
        var percentage = totalCost <= 0 ? 0 : (double)(amount / totalCost * 100m);

        return new CostBreakdown
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            CostSheetId = costSheetId,
            Category = category,
            Amount = decimal.Round(amount, 2),
            Percentage = percentage,
            Justification = justification,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = userId
        };
    }

    private static CostSheetDto ToDto(CostSheet sheet)
    {
        return new CostSheetDto
        {
            Id = sheet.Id,
            TenderId = sheet.TenderId,
            ProjectCost = sheet.ProjectCost,
            ProposedBidPrice = sheet.ProposedBidPrice,
            ProposedMargin = sheet.ProposedMargin,
            MarginPercentage = (decimal)sheet.MarginPercentage,
            PricingStrategy = sheet.PricingStrategy,
            Status = sheet.CompletedAt.HasValue ? "Completed" : "Pending",
            CreatedAt = sheet.CreatedAt,
            UpdatedAt = sheet.UpdatedAt,
            CreatedBy = sheet.CreatedBy,
            Breakdowns = (sheet.Breakdowns ?? new List<CostBreakdown>())
                .Select(b => new CostBreakdownDto
                {
                    Id = b.Id,
                    Category = b.Category,
                    Description = b.Justification ?? b.Category,
                    Amount = b.Amount,
                    Quantity = 1,
                    UnitPrice = b.Amount
                })
                .ToList()
        };
    }
}
