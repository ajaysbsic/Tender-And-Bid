namespace TABMS.API.Modules.FeasibilityTracker.Services;

using Microsoft.EntityFrameworkCore;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Models;

public interface IFeasibilityTrackerService
{
    Task<FeasibilityAssessmentDto> AssessAsync(AssessFeasibilityRequest request, CancellationToken cancellationToken = default);
}

public class FeasibilityTrackerService : IFeasibilityTrackerService
{
    private readonly TabmsDbContext _dbContext;

    public FeasibilityTrackerService(TabmsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<FeasibilityAssessmentDto> AssessAsync(AssessFeasibilityRequest request, CancellationToken cancellationToken = default)
    {
        var tender = await _dbContext.Tenders
            .Include(t => t.Documents)
            .Include(t => t.ComplianceAssessments)
            .Include(t => t.RiskAssessments)
            .Include(t => t.CostSheets)
            .FirstOrDefaultAsync(t => t.Id == request.TenderId && !t.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Tender {request.TenderId} not found");

        var latestCompliance = tender.ComplianceAssessments?.OrderByDescending(c => c.CompletedAt ?? DateTime.MinValue).FirstOrDefault();
        var latestRisk = tender.RiskAssessments?.OrderByDescending(r => r.CompletedAt ?? DateTime.MinValue).FirstOrDefault();
        var latestCost = tender.CostSheets?.OrderByDescending(c => c.CompletedAt ?? DateTime.MinValue).FirstOrDefault();

        var constraints = new List<string>();
        var strengths = new List<string>();

        var technical = 50m;
        if (tender.Documents.Any(d => d.Status == "Parsed"))
        {
            technical += 20;
            strengths.Add("Tender documents parsed and available for technical review.");
        }
        else
        {
            constraints.Add("No parsed document available for technical assessment.");
        }

        if (latestCompliance != null)
        {
            if (latestCompliance.IsCompliant)
            {
                technical += 15;
                strengths.Add("Compliance baseline satisfied.");
            }
            else
            {
                technical -= Math.Min(latestCompliance.DeviationCount * 3, 20);
                constraints.Add($"Compliance deviations identified: {latestCompliance.DeviationCount}.");
            }
        }
        else
        {
            constraints.Add("Compliance assessment not completed.");
            technical -= 5;
        }

        var commercial = 55m;
        if ((tender.EstimatedBudget ?? 0) > 0)
        {
            strengths.Add("Estimated budget is available.");
            commercial += 10;
        }
        else
        {
            constraints.Add("Estimated budget missing for commercial confidence.");
            commercial -= 10;
        }

        if (latestCost != null)
        {
            var margin = latestCost.MarginPercentage;
            if (margin >= 12)
            {
                strengths.Add("Projected margin is healthy.");
                commercial += 15;
            }
            else if (margin >= 8)
            {
                commercial += 8;
            }
            else
            {
                constraints.Add("Projected margin is low.");
                commercial -= 8;
            }
        }
        else
        {
            constraints.Add("Cost estimation not completed.");
            commercial -= 8;
        }

        var delivery = 60m;
        var daysToDeadline = (tender.TenderDeadline - DateTime.UtcNow).TotalDays;
        if (daysToDeadline < 7)
        {
            constraints.Add("Very short timeline to tender deadline.");
            delivery -= 25;
        }
        else if (daysToDeadline < 21)
        {
            constraints.Add("Moderate schedule pressure before deadline.");
            delivery -= 10;
        }
        else
        {
            strengths.Add("Adequate lead time for submission.");
            delivery += 10;
        }

        if (latestRisk != null)
        {
            if (latestRisk.OverallRiskScore >= 75)
            {
                constraints.Add("Risk exposure is critical.");
                delivery -= 20;
            }
            else if (latestRisk.OverallRiskScore >= 55)
            {
                constraints.Add("Risk exposure is elevated.");
                delivery -= 12;
            }
            else
            {
                strengths.Add("Risk profile is manageable.");
                delivery += 5;
            }
        }
        else
        {
            constraints.Add("Risk assessment not completed.");
            delivery -= 10;
        }

        technical = Math.Clamp(technical, 0, 100);
        commercial = Math.Clamp(commercial, 0, 100);
        delivery = Math.Clamp(delivery, 0, 100);

        var overall = Math.Round((technical * 0.4m) + (commercial * 0.35m) + (delivery * 0.25m), 2);
        var isFeasible = overall >= 60;
        var recommendation = overall >= 75 ? "Go" : overall >= 60 ? "Conditional Go" : "No Go";

        if (constraints.Count == 0)
        {
            constraints.Add("No major constraints identified.");
        }

        if (strengths.Count == 0)
        {
            strengths.Add("Baseline feasibility available but requires deeper validation.");
        }

        return new FeasibilityAssessmentDto
        {
            TenderId = tender.Id,
            TechnicalFeasibilityScore = technical,
            CommercialFeasibilityScore = commercial,
            DeliveryFeasibilityScore = delivery,
            OverallFeasibilityScore = overall,
            IsFeasible = isFeasible,
            Recommendation = recommendation,
            KeyConstraints = constraints,
            KeyStrengths = strengths
        };
    }
}
