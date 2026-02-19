namespace TABMS.API.Modules.Intelligence.Services;

using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Modules.DocumentIntelligence.Services;
using TABMS.API.Shared.DTOs;

public interface ILOTAMComparisonService
{
    Task<LotamComparisonResultDto> AnalyzeAsync(Guid tenderId, AnalyzeLotamRequest request, CancellationToken cancellationToken = default);
    Task<List<LotamWinnerDto>> GetTopWinnersAsync(Guid tenderId, int top = 5, CancellationToken cancellationToken = default);
}

public class LOTAMComparisonService : ILOTAMComparisonService
{
    private static readonly char[] TokenSeparators = [' ', '\t', '\r', '\n', ',', '.', ';', ':', '-', '_', '/', '\\', '(', ')', '[', ']', '{', '}', '&'];

    private readonly TabmsDbContext _dbContext;
    private readonly IIntelligenceService _intelligenceService;
    private readonly IDocumentParsingService _documentParsingService;
    private readonly ILogger<LOTAMComparisonService> _logger;

    public LOTAMComparisonService(
        TabmsDbContext dbContext,
        IIntelligenceService intelligenceService,
        IDocumentParsingService documentParsingService,
        ILogger<LOTAMComparisonService> logger)
    {
        _dbContext = dbContext;
        _intelligenceService = intelligenceService;
        _documentParsingService = documentParsingService;
        _logger = logger;
    }

    public async Task<LotamComparisonResultDto> AnalyzeAsync(Guid tenderId, AnalyzeLotamRequest request, CancellationToken cancellationToken = default)
    {
        var tender = await _dbContext.Tenders
            .FirstOrDefaultAsync(t => t.Id == tenderId && !t.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Tender {tenderId} not found");

        var tenderBytes = await ReadFormFileAsync(request.TenderDocument, cancellationToken);
        var lotamBytes = await ReadFormFileAsync(request.LotamDocument, cancellationToken);

        var tenderParseResult = await _documentParsingService.ParseTransientDocumentAsync(
            request.TenderDocument.FileName,
            tenderBytes,
            cancellationToken);

        var lotamParseResult = await _documentParsingService.ParseTransientDocumentAsync(
            request.LotamDocument.FileName,
            lotamBytes,
            cancellationToken);

        var countryCode = (tender.CountryCode ?? string.Empty).Trim().ToUpperInvariant();
        if (countryCode != "SA")
        {
            var fallbackInsights = await _intelligenceService.GetInsightsAsync(tenderId, 5, cancellationToken);
            return new LotamComparisonResultDto
            {
                TenderId = tenderId,
                CountryCode = countryCode,
                LotamApplied = false,
                IsEligible = true,
                EligibilitySummary = "LOTAM comparison is Saudi-only. Default intelligence flow applied.",
                RequirementMatchScore = fallbackInsights.AverageSimilarityScore,
                ConfidenceScore = 0.55m,
                KeyFactors =
                [
                    $"Similar tenders available: {fallbackInsights.SimilarTenderCount}",
                    $"Average similarity score: {fallbackInsights.AverageSimilarityScore}",
                    "No LOTAM-specific constraints were evaluated for this country"
                ],
                TopWinningCompanies = [],
                TenderDocumentExtraction = ToExtractionSummary(tenderParseResult),
                LotamDocumentExtraction = ToExtractionSummary(lotamParseResult),
                FallbackFlowMessage = "Use the regular intelligence, compliance, and decision modules for non-Saudi tenders."
            };
        }

        var tenderText = tenderParseResult.ExtractedText;
        var lotamText = lotamParseResult.ExtractedText;

        var lotamRequirements = ExtractRequirementKeywords(lotamText);
        var tenderKeywords = Tokenize(tenderText);

        var matchedCount = lotamRequirements.Count == 0
            ? 0
            : lotamRequirements.Count(keyword => tenderKeywords.Contains(keyword));

        var matchScore = lotamRequirements.Count == 0
            ? 0m
            : decimal.Round((decimal)matchedCount / lotamRequirements.Count, 4);

        var blockingFlags = FindBlockingFlags(tenderText);
        var isEligible = matchScore >= 0.60m && blockingFlags.Count == 0;

        var ineligibilityReasons = new List<string>();
        if (matchScore < 0.60m)
        {
            ineligibilityReasons.Add($"LOTAM requirement match score is {matchScore:P0}, below threshold (60%).");
        }

        if (blockingFlags.Count > 0)
        {
            ineligibilityReasons.AddRange(blockingFlags);
        }

        var topWinners = await GetTopWinnersAsync(tenderId, request.TopWinners, cancellationToken);
        var keyFactors = BuildKeyFactors(lotamRequirements.Count, matchedCount, topWinners);
        var confidence = decimal.Round(Math.Clamp((matchScore * 0.8m) + (topWinners.Count > 0 ? 0.2m : 0.1m), 0m, 1m), 4);

        _logger.LogInformation(
            "LOTAM analysis completed. TenderId={TenderId}, IsEligible={IsEligible}, MatchScore={MatchScore}",
            tenderId,
            isEligible,
            matchScore);

        return new LotamComparisonResultDto
        {
            TenderId = tenderId,
            CountryCode = countryCode,
            LotamApplied = true,
            IsEligible = isEligible,
            EligibilitySummary = isEligible
                ? "Tender is eligible under current LOTAM heuristic checks."
                : "Tender is not eligible under current LOTAM heuristic checks.",
            RequirementMatchScore = matchScore,
            ConfidenceScore = confidence,
            KeyFactors = keyFactors,
            IneligibilityReasons = ineligibilityReasons,
            TopWinningCompanies = topWinners,
            TenderDocumentExtraction = ToExtractionSummary(tenderParseResult),
            LotamDocumentExtraction = ToExtractionSummary(lotamParseResult)
        };
    }

    public async Task<List<LotamWinnerDto>> GetTopWinnersAsync(Guid tenderId, int top = 5, CancellationToken cancellationToken = default)
    {
        var normalizedTop = Math.Clamp(top, 1, 10);

        var tender = await _dbContext.Tenders
            .FirstOrDefaultAsync(t => t.Id == tenderId && !t.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Tender {tenderId} not found");

        var countryCode = (tender.CountryCode ?? string.Empty).Trim().ToUpperInvariant();
        if (countryCode != "SA")
        {
            return [];
        }

        var wonTenders = await _dbContext.Tenders
            .Where(t => !t.IsDeleted
                        && (t.CountryCode ?? string.Empty).ToUpper() == "SA"
                        && (t.Status == "Won" || t.Status == "Awarded")
                        && !string.IsNullOrWhiteSpace(t.CreatedBy))
            .Select(t => new { Company = t.CreatedBy, t.Industry })
            .ToListAsync(cancellationToken);

        if (wonTenders.Count == 0)
        {
            return [];
        }

        return wonTenders
            .GroupBy(x => x.Company.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(group => new LotamWinnerDto
            {
                CompanyName = group.Key,
                WonTenderCount = group.Count(),
                PrimaryIndustry = group
                    .Where(x => !string.IsNullOrWhiteSpace(x.Industry))
                    .GroupBy(x => x.Industry!.Trim(), StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(x => x.Count())
                    .Select(x => x.Key)
                    .FirstOrDefault() ?? "Unknown"
            })
            .OrderByDescending(x => x.WonTenderCount)
            .ThenBy(x => x.CompanyName)
            .Take(normalizedTop)
            .ToList();
    }

    private static List<string> BuildKeyFactors(int requirementCount, int matchedCount, List<LotamWinnerDto> topWinners)
    {
        var factors = new List<string>
        {
            $"LOTAM requirements identified: {requirementCount}",
            $"Matched requirements in tender: {matchedCount}"
        };

        if (topWinners.Count > 0)
        {
            var leader = topWinners[0];
            factors.Add($"Top historical winner: {leader.CompanyName} ({leader.WonTenderCount} wins)");
        }
        else
        {
            factors.Add("No historical Saudi winners available in current dataset");
        }

        return factors;
    }

    private static LotamExtractionSummaryDto ToExtractionSummary(ParsedDocumentResult parseResult)
    {
        return new LotamExtractionSummaryDto
        {
            ClauseCount = parseResult.ClauseCount,
            SourceTypes = parseResult.SourceTypes,
            TableRowCount = parseResult.TableRowCount,
            OcrHookTriggered = parseResult.OcrHookTriggered,
            UsedFallback = parseResult.UsedFallback
        };
    }

    private static async Task<byte[]> ReadFormFileAsync(IFormFile file, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory, cancellationToken);
        return memory.ToArray();
    }

    private static HashSet<string> ExtractRequirementKeywords(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var lines = text
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Where(l => l.Length >= 12)
            .Select(l => l.Trim())
            .Where(l => Regex.IsMatch(l, "\\b(shall|required|must|mandatory|eligibility|certificate|compliance)\\b", RegexOptions.IgnoreCase));

        var tokens = lines
            .SelectMany(Tokenize)
            .Where(token => token.Length > 2)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return tokens;
    }

    private static HashSet<string> Tokenize(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        return text
            .ToLowerInvariant()
            .Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries)
            .Where(x => x.Length > 2)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static List<string> FindBlockingFlags(string tenderText)
    {
        if (string.IsNullOrWhiteSpace(tenderText))
        {
            return ["No extractable tender text available from the uploaded file"];
        }

        var checks = new[]
        {
            (Pattern: "blacklist|blacklisted|disqualified", Reason: "Potential disqualification markers detected"),
            (Pattern: "missing\\s+certificate|certificate\\s+not\\s+provided", Reason: "Potential missing certification markers detected")
        };

        var reasons = new List<string>();
        foreach (var (pattern, reason) in checks)
        {
            if (Regex.IsMatch(tenderText, pattern, RegexOptions.IgnoreCase))
            {
                reasons.Add(reason);
            }
        }

        return reasons;
    }
}