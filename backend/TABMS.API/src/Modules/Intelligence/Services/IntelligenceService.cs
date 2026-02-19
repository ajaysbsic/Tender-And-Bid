namespace TABMS.API.Modules.Intelligence.Services;

using Microsoft.EntityFrameworkCore;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Models;

public interface IIntelligenceService
{
    Task<List<SimilarTenderDto>> GetSimilarTendersAsync(Guid tenderId, int top = 5, CancellationToken cancellationToken = default);
    Task<List<SimilarTenderDto>> RefreshSimilarityAsync(Guid tenderId, string tenantId, string userId, int top = 5, CancellationToken cancellationToken = default);
    Task<TenderIntelligenceDto> GetInsightsAsync(Guid tenderId, int top = 5, CancellationToken cancellationToken = default);
}

public class IntelligenceService : IIntelligenceService
{
    private readonly TabmsDbContext _dbContext;
    private readonly ILogger<IntelligenceService> _logger;

    public IntelligenceService(TabmsDbContext dbContext, ILogger<IntelligenceService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<List<SimilarTenderDto>> GetSimilarTendersAsync(Guid tenderId, int top = 5, CancellationToken cancellationToken = default)
    {
        var normalizedTop = Math.Clamp(top, 1, 20);

        var existing = await _dbContext.TenderSimilarities
            .Include(s => s.HistoricalTender)
            .Where(s => s.CurrentTenderId == tenderId && !s.IsDeleted)
            .OrderByDescending(s => s.SimilarityScore)
            .Take(normalizedTop)
            .ToListAsync(cancellationToken);

        if (existing.Count == 0)
        {
            return await RefreshSimilarityAsync(tenderId, string.Empty, "system", normalizedTop, cancellationToken);
        }

        return existing.Select(ToSimilarTenderDto).ToList();
    }

    public async Task<List<SimilarTenderDto>> RefreshSimilarityAsync(Guid tenderId, string tenantId, string userId, int top = 5, CancellationToken cancellationToken = default)
    {
        var normalizedTop = Math.Clamp(top, 1, 20);

        var currentTender = await _dbContext.Tenders
            .FirstOrDefaultAsync(t => t.Id == tenderId && !t.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Tender {tenderId} not found");

        var candidates = await _dbContext.Tenders
            .Include(t => t.CostSheets)
            .Include(t => t.BidDecisions)
            .Where(t => t.Id != tenderId && !t.IsDeleted)
            .OrderByDescending(t => t.CreatedAt)
            .Take(200)
            .ToListAsync(cancellationToken);

        var ranked = candidates
            .Select(c => new
            {
                Tender = c,
                Score = CalculateSimilarity(currentTender, c)
            })
            .OrderByDescending(x => x.Score)
            .Take(normalizedTop)
            .ToList();

        var existing = await _dbContext.TenderSimilarities
            .Where(s => s.CurrentTenderId == tenderId && !s.IsDeleted)
            .ToListAsync(cancellationToken);

        if (existing.Count > 0)
        {
            _dbContext.TenderSimilarities.RemoveRange(existing);
        }

        var rows = new List<TenderSimilarity>();
        foreach (var item in ranked)
        {
            var latestCost = item.Tender.CostSheets?.OrderByDescending(c => c.CompletedAt ?? DateTime.MinValue).FirstOrDefault();
            var latestDecision = item.Tender.BidDecisions?.OrderByDescending(b => b.DecisionDate ?? DateTime.MinValue).FirstOrDefault();

            rows.Add(new TenderSimilarity
            {
                Id = Guid.NewGuid(),
                TenantId = string.IsNullOrWhiteSpace(tenantId) ? currentTender.TenantId : tenantId,
                CurrentTenderId = tenderId,
                HistoricalTenderId = item.Tender.Id,
                SimilarityScore = (double)item.Score,
                HistoricalOutcome = ResolveOutcome(item.Tender, latestDecision),
                HistoricalBidPrice = latestCost?.ProposedBidPrice,
                HistoricalWinProbability = latestDecision?.WinProbability,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            });
        }

        if (rows.Count > 0)
        {
            await _dbContext.TenderSimilarities.AddRangeAsync(rows, cancellationToken);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Tender similarity refreshed. TenderId={TenderId}, Count={Count}", tenderId, rows.Count);

        var enriched = await _dbContext.TenderSimilarities
            .Include(s => s.HistoricalTender)
            .Where(s => s.CurrentTenderId == tenderId && !s.IsDeleted)
            .OrderByDescending(s => s.SimilarityScore)
            .ToListAsync(cancellationToken);

        return enriched.Select(ToSimilarTenderDto).ToList();
    }

    public async Task<TenderIntelligenceDto> GetInsightsAsync(Guid tenderId, int top = 5, CancellationToken cancellationToken = default)
    {
        var similar = await GetSimilarTendersAsync(tenderId, top, cancellationToken);

        var avgSimilarity = similar.Count == 0 ? 0 : similar.Average(s => s.SimilarityScore);
        var bidPrices = similar.Where(s => s.HistoricalBidPrice.HasValue).Select(s => s.HistoricalBidPrice!.Value).ToList();
        var winProb = similar.Where(s => s.HistoricalWinProbability.HasValue).Select(s => s.HistoricalWinProbability!.Value).ToList();

        return new TenderIntelligenceDto
        {
            TenderId = tenderId,
            SimilarTenderCount = similar.Count,
            AverageSimilarityScore = decimal.Round(avgSimilarity, 4),
            AverageHistoricalBidPrice = bidPrices.Count == 0 ? null : decimal.Round(bidPrices.Average(), 2),
            AverageHistoricalWinProbability = winProb.Count == 0 ? null : decimal.Round(winProb.Average(), 4),
            SimilarTenders = similar
        };
    }

    private static decimal CalculateSimilarity(Tender current, Tender historical)
    {
        var currentTokens = Tokenize($"{current.ProjectName} {current.Description} {current.Industry} {current.CountryCode}");
        var historicalTokens = Tokenize($"{historical.ProjectName} {historical.Description} {historical.Industry} {historical.CountryCode}");

        var textSimilarity = Jaccard(currentTokens, historicalTokens);

        var currentBudget = current.EstimatedBudget ?? 0;
        var historicalBudget = historical.EstimatedBudget ?? 0;
        var budgetSimilarity = 0.5m;
        if (currentBudget > 0 && historicalBudget > 0)
        {
            var max = Math.Max(currentBudget, historicalBudget);
            var diff = Math.Abs(currentBudget - historicalBudget);
            budgetSimilarity = max == 0 ? 0.5m : 1m - (diff / max);
        }

        var industrySimilarity = string.Equals(current.Industry, historical.Industry, StringComparison.OrdinalIgnoreCase) ? 1m : 0m;

        var weighted = (textSimilarity * 0.7m) + (budgetSimilarity * 0.2m) + (industrySimilarity * 0.1m);
        return decimal.Round(Math.Clamp(weighted, 0m, 1m), 4);
    }

    private static HashSet<string> Tokenize(string input)
    {
        var separators = new[] { ' ', '\t', '\r', '\n', ',', '.', ';', ':', '-', '_', '/', '\\', '(', ')', '[', ']', '{', '}', '&' };
        return input
            .ToLowerInvariant()
            .Split(separators, StringSplitOptions.RemoveEmptyEntries)
            .Where(x => x.Length > 2)
            .ToHashSet();
    }

    private static decimal Jaccard(HashSet<string> a, HashSet<string> b)
    {
        if (a.Count == 0 && b.Count == 0)
        {
            return 1m;
        }

        var intersection = a.Intersect(b).Count();
        var union = a.Union(b).Count();
        return union == 0 ? 0m : (decimal)intersection / union;
    }

    private static string ResolveOutcome(Tender historicalTender, BidDecision? latestDecision)
    {
        if (!string.IsNullOrWhiteSpace(historicalTender.Status) &&
            (historicalTender.Status.Equals("Won", StringComparison.OrdinalIgnoreCase) ||
             historicalTender.Status.Equals("Lost", StringComparison.OrdinalIgnoreCase)))
        {
            return historicalTender.Status;
        }

        if (latestDecision == null)
        {
            return "Unknown";
        }

        return latestDecision.Recommendation switch
        {
            "Bid" => "Bid",
            "No Bid" => "No Bid",
            _ => "Hold"
        };
    }

    private static SimilarTenderDto ToSimilarTenderDto(TenderSimilarity row)
    {
        return new SimilarTenderDto
        {
            CurrentTenderId = row.CurrentTenderId,
            HistoricalTenderId = row.HistoricalTenderId,
            HistoricalProjectName = row.HistoricalTender?.ProjectName ?? string.Empty,
            SimilarityScore = decimal.Round((decimal)row.SimilarityScore, 4),
            HistoricalOutcome = row.HistoricalOutcome,
            HistoricalBidPrice = row.HistoricalBidPrice,
            HistoricalWinProbability = row.HistoricalWinProbability.HasValue ? decimal.Round((decimal)row.HistoricalWinProbability.Value, 4) : null
        };
    }
}
