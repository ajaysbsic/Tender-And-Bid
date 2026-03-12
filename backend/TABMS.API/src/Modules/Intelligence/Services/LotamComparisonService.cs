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
    private static readonly HashSet<string> Stopwords =
    [
        "the", "and", "for", "with", "from", "that", "this", "shall", "must", "required", "requirement", "criteria",
        "tender", "proposal", "company", "companies", "vendor", "bidders", "bidder", "services", "service", "project"
    ];

    private readonly TabmsDbContext _dbContext;
    private readonly IDocumentParsingService _documentParsingService;
    private readonly ILogger<LOTAMComparisonService> _logger;

    public LOTAMComparisonService(
        TabmsDbContext dbContext,
        IDocumentParsingService documentParsingService,
        ILogger<LOTAMComparisonService> logger)
    {
        _dbContext = dbContext;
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
            var extractionAverage = decimal.Round((tenderParseResult.ExtractionQualityScore + lotamParseResult.ExtractionQualityScore) / 2m, 4);
            return new LotamComparisonResultDto
            {
                TenderId = tenderId,
                CountryCode = countryCode,
                LotamApplied = false,
                IsEligible = true,
                EligibilitySummary = "LOTAM comparison is Saudi-only. Uploaded documents were parsed but LOTAM eligibility rules were not applied.",
                RequirementMatchScore = 0m,
                ConfidenceScore = decimal.Round(Math.Clamp(0.25m + (extractionAverage * 0.5m), 0m, 1m), 4),
                KeyFactors = ["Non-Saudi country code detected", "Eligibility matrix requires Saudi LOTAM context", $"Extraction quality average: {extractionAverage:P0}"],
                TopWinningCompanies = [],
                TenderDocumentExtraction = ToExtractionSummary(tenderParseResult),
                LotamDocumentExtraction = ToExtractionSummary(lotamParseResult),
                EvaluatedCompanyCount = 0,
                EligibleCompanyCount = 0,
                CompanyEvaluations = [],
                EligibleCompanies = [],
                FallbackFlowMessage = "Use standard tender intelligence and decision workflows for non-Saudi tenders."
            };
        }

        var tenderText = tenderParseResult.ExtractedText;
        var lotamText = lotamParseResult.ExtractedText;

        var companyProfiles = ExtractCompanyProfiles(lotamParseResult);
        var eligibilityRequirements = BuildEligibilityRequirements(tenderText);
        var evaluations = companyProfiles
            .Select(profile => EvaluateCompany(profile, eligibilityRequirements))
            .OrderByDescending(e => e.IsEligible)
            .ThenByDescending(e => e.MatchScore)
            .ThenBy(e => e.CompanyName)
            .ToList();

        var eligibleCompanies = evaluations.Where(e => e.IsEligible).ToList();
        var overallMatchScore = evaluations.Count == 0 ? 0m : decimal.Round(evaluations.Average(e => e.MatchScore), 4);
        var isEligible = eligibleCompanies.Count > 0;
        var extractionQualityAverage = decimal.Round((tenderParseResult.ExtractionQualityScore + lotamParseResult.ExtractionQualityScore) / 2m, 4);
        var confidence = decimal.Round(Math.Clamp((overallMatchScore * 0.65m) + (extractionQualityAverage * 0.35m), 0m, 1m), 4);

        var keyFactors = new List<string>
        {
            $"Companies extracted from LOTAM upload: {evaluations.Count}",
            $"Tender eligibility requirements identified: {eligibilityRequirements.Count}",
            $"Eligible companies found: {eligibleCompanies.Count}",
            $"Tender extraction quality: {tenderParseResult.ExtractionQualityBand} ({tenderParseResult.ExtractionQualityScore:P0})",
            $"LOTAM extraction quality: {lotamParseResult.ExtractionQualityBand} ({lotamParseResult.ExtractionQualityScore:P0})"
        };

        var ineligibilityReasons = isEligible
            ? new List<string>()
            : new List<string>
            {
                "No companies from uploaded LOTAM list satisfied tender-derived requirements.",
                "Review tender requirement extraction and LOTAM company profile quality."
            };

        _logger.LogInformation(
            "LOTAM analysis completed. TenderId={TenderId}, IsEligible={IsEligible}, CompaniesEvaluated={CompaniesEvaluated}, EligibleCompanies={EligibleCompanies}",
            tenderId,
            isEligible,
            evaluations.Count,
            eligibleCompanies.Count);

        return new LotamComparisonResultDto
        {
            TenderId = tenderId,
            CountryCode = countryCode,
            LotamApplied = true,
            IsEligible = isEligible,
            EligibilitySummary = isEligible
                ? $"{eligibleCompanies.Count} companies from the uploaded LOTAM list are eligible for this tender."
                : "No uploaded LOTAM companies are currently eligible for this tender.",
            RequirementMatchScore = overallMatchScore,
            ConfidenceScore = confidence,
            KeyFactors = keyFactors,
            IneligibilityReasons = ineligibilityReasons,
            EvaluatedCompanyCount = evaluations.Count,
            EligibleCompanyCount = eligibleCompanies.Count,
            CompanyEvaluations = evaluations,
            EligibleCompanies = eligibleCompanies,
            TopWinningCompanies = [],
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

    private static List<LotamCompanyProfile> ExtractCompanyProfiles(ParsedDocumentResult lotamParseResult)
    {
        var profiles = new Dictionary<string, LotamCompanyProfile>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in lotamParseResult.TableRows.Where(r => r.Cells.Count > 0))
        {
            var companyName = NormalizeCompanyName(row.Cells[0]);
            if (string.IsNullOrWhiteSpace(companyName))
            {
                continue;
            }

            var profileText = string.Join(' ', row.Cells);
            profiles[companyName] = new LotamCompanyProfile(companyName, profileText);
        }

        foreach (var line in SplitLines(lotamParseResult.ExtractedText).Take(3000))
        {
            var companyName = ExtractCompanyNameFromLine(line);
            if (string.IsNullOrWhiteSpace(companyName))
            {
                continue;
            }

            if (profiles.TryGetValue(companyName, out var existing))
            {
                profiles[companyName] = existing with { ProfileText = $"{existing.ProfileText} {line}".Trim() };
            }
            else
            {
                profiles[companyName] = new LotamCompanyProfile(companyName, line);
            }
        }

        return profiles.Values.ToList();
    }

    private static List<TenderEligibilityRequirement> BuildEligibilityRequirements(string tenderText)
    {
        if (string.IsNullOrWhiteSpace(tenderText))
        {
            return [];
        }

        var lines = SplitLines(tenderText)
            .Where(line => Regex.IsMatch(line, "\b(must|required|mandatory|eligibility|qualification|criteria|certificate|license|experience|registration)\b", RegexOptions.IgnoreCase))
            .Take(1000)
            .ToList();

        var requirements = new List<TenderEligibilityRequirement>();
        var index = 0;
        foreach (var line in lines)
        {
            var tokens = Tokenize(line)
                .Where(token => token.Length > 2 && !Stopwords.Contains(token))
                .Take(8)
                .ToList();

            if (tokens.Count == 0)
            {
                continue;
            }

            requirements.Add(new TenderEligibilityRequirement(
                $"REQ-{++index:000}",
                line,
                tokens));
        }

        return requirements;
    }

    private static LotamCompanyEligibilityDto EvaluateCompany(LotamCompanyProfile company, List<TenderEligibilityRequirement> requirements)
    {
        var companyTokens = Tokenize(company.ProfileText);
        var matched = new List<string>();
        var missing = new List<string>();

        foreach (var requirement in requirements)
        {
            var hasMatch = requirement.KeyTokens.Any(token => companyTokens.Contains(token));
            if (hasMatch)
            {
                matched.Add(requirement.Label);
            }
            else
            {
                missing.Add(requirement.Label);
            }
        }

        var disqualifyingFlags = FindCompanyDisqualifyingFlags(company.ProfileText);
        var requirementMatchScore = requirements.Count == 0
            ? 0m
            : decimal.Round((decimal)matched.Count / requirements.Count, 4);

        var isEligible = requirements.Count > 0
            && requirementMatchScore >= 0.35m
            && disqualifyingFlags.Count == 0;

        var reasons = new List<string>
        {
            $"Matched requirements: {matched.Count}/{Math.Max(requirements.Count, 1)}",
            $"Computed match score: {requirementMatchScore:P0}"
        };

        if (disqualifyingFlags.Count > 0)
        {
            reasons.AddRange(disqualifyingFlags);
        }

        if (!isEligible && disqualifyingFlags.Count == 0)
        {
            reasons.Add("Requirement match is below threshold for eligibility.");
        }

        return new LotamCompanyEligibilityDto
        {
            CompanyName = company.CompanyName,
            IsEligible = isEligible,
            MatchScore = requirementMatchScore,
            MatchedRequirements = matched,
            MissingRequirements = missing,
            Reasons = reasons
        };
    }

    private static LotamExtractionSummaryDto ToExtractionSummary(ParsedDocumentResult parseResult)
    {
        return new LotamExtractionSummaryDto
        {
            ClauseCount = parseResult.ClauseCount,
            SourceTypes = parseResult.SourceTypes,
            TableRowCount = parseResult.TableRowCount,
            OcrHookTriggered = parseResult.OcrHookTriggered,
            UsedFallback = parseResult.UsedFallback,
            ExtractionQualityScore = parseResult.ExtractionQualityScore,
            ExtractionQualityBand = parseResult.ExtractionQualityBand
        };
    }

    private static async Task<byte[]> ReadFormFileAsync(IFormFile file, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory, cancellationToken);
        return memory.ToArray();
    }

    private static IEnumerable<string> SplitLines(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        return text
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => line.Length > 5);
    }

    private static string NormalizeCompanyName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = Regex.Replace(value.Trim(), "\\s+", " ");
        if (normalized.Length < 3)
        {
            return string.Empty;
        }

        return normalized;
    }

    private static string ExtractCompanyNameFromLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return string.Empty;
        }

        if (!Regex.IsMatch(line, "\\b(company|co\\.?|inc\\.?|ltd\\.?|llc|corp\\.?|group|trading|contracting|services|solutions|est\\.)\\b", RegexOptions.IgnoreCase))
        {
            return string.Empty;
        }

        var candidate = line.Split(new[] { '|', ';', ',' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? line;
        return NormalizeCompanyName(candidate);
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

    private static List<string> FindCompanyDisqualifyingFlags(string companyProfile)
    {
        if (string.IsNullOrWhiteSpace(companyProfile))
        {
            return ["Company profile text is missing in LOTAM data"];
        }

        var checks = new[]
        {
            (Pattern: "blacklist|blacklisted|disqualified|suspended", Reason: "Disqualification or blacklist marker detected"),
            (Pattern: "expired\\s+license|license\\s+expired", Reason: "License expiry marker detected"),
            (Pattern: "certificate\\s+not\\s+provided|missing\\s+certificate", Reason: "Missing certificate marker detected")
        };

        var reasons = new List<string>();
        foreach (var (pattern, reason) in checks)
        {
            if (Regex.IsMatch(companyProfile, pattern, RegexOptions.IgnoreCase))
            {
                reasons.Add(reason);
            }
        }

        return reasons;
    }

    private sealed record LotamCompanyProfile(string CompanyName, string ProfileText);

    private sealed record TenderEligibilityRequirement(string RequirementId, string Label, List<string> KeyTokens);
}