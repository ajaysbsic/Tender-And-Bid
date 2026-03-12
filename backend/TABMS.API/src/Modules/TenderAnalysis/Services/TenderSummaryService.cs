namespace TABMS.API.Modules.TenderAnalysis.Services;

using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Infrastructure.Persistence.Repositories;
using TABMS.API.Shared.Models;
using TABMS.API.AI.AIOrchestration;
using TABMS.API.Shared.DTOs;

public interface ITenderSummaryService
{
    /// <summary>
    /// Generate or refresh a long-form summary for the document and persist to the
    /// corresponding TenderAnalysis row. Returns the updated analysis.
    /// </summary>
    Task<TenderAnalysis> GenerateSummaryAsync(Guid documentId, CancellationToken cancellationToken = default);
}

public class TenderSummaryService : ITenderSummaryService
{
    private const string CategoryMetadataKey = "CategorySummariesJson";
    private const string CategoryCoverageKey = "MandatoryCategoryCoverage";

    private static readonly (string Key, string Title, string Pattern)[] MandatoryCategories =
    [
        ("purpose_scope", "Purpose/Scope", "purpose|scope|objective|overview|project background"),
        ("key_dates_deadlines", "Key Dates & Deadlines", "deadline|closing date|submission date|last date|due date|timeline|schedule"),
        ("eligibility_qualification", "Eligibility & Qualification Criteria", "eligibility|qualification|experience|pre-qualification|financial capability|certification"),
        ("technical_commercial_requirements", "Technical/Commercial Requirements", "technical requirement|specification|commercial|pricing|payment|boq|quantity"),
        ("compliance_legal_clauses", "Compliance/Legal Clauses", "compliance|legal|regulation|law|contract|terms and conditions|penalty|liability"),
        ("risks_red_flags", "Risks & Red Flags", "risk|red flag|disqualif|blacklist|penalty|delay|missing|non-compliance")
    ];

    private readonly IRepository<Document> _documentRepository;
    private readonly IRepository<TenderAnalysis> _analysisRepository;
    private readonly IAIOrchestrator _aiOrchestrator;
    private readonly ILogger<TenderSummaryService> _logger;
    private readonly TabmsDbContext _dbContext; // for checking feature flags

    public TenderSummaryService(
        IRepository<Document> documentRepository,
        IRepository<TenderAnalysis> analysisRepository,
        IAIOrchestrator aiOrchestrator,
        ILogger<TenderSummaryService> logger,
        TabmsDbContext dbContext)
    {
        _documentRepository = documentRepository;
        _analysisRepository = analysisRepository;
        _aiOrchestrator = aiOrchestrator;
        _logger = logger;
        _dbContext = dbContext;
    }

    public async Task<TenderAnalysis> GenerateSummaryAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        var document = await _documentRepository.GetByIdAsync(documentId, cancellationToken)
            ?? throw new InvalidOperationException($"Document {documentId} not found");

        // feature toggle: if flag disabled, just return existing (or new) analysis without calling AI
        var flagEnabled = await _dbContext.FeatureFlags
            .AnyAsync(f => !f.IsDeleted && f.TenantId == document.TenantId && f.FeatureName == "SummaryGeneration" && f.IsEnabled,
                cancellationToken);

        if (!flagEnabled)
        {
            _logger.LogInformation("Summary generation disabled for tenant {TenantId}", document.TenantId);
            var existing = await _analysisRepository.FirstOrDefaultAsync(a => a.TenderId == document.TenderId && a.TenantId == document.TenantId, cancellationToken);
            return existing ?? new TenderAnalysis { TenantId = document.TenantId, TenderId = document.TenderId };
        }

        var existingAnalysis = await _analysisRepository.FirstOrDefaultAsync(
            a => a.TenderId == document.TenderId && a.TenantId == document.TenantId,
            cancellationToken);

        var isNewAnalysis = existingAnalysis == null;
        var analysis = existingAnalysis
            ?? new TenderAnalysis
            {
                Id = Guid.NewGuid(),
                TenantId = document.TenantId,
                TenderId = document.TenderId,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = "system"
            };

        var categorySummaries = ExtractCategorySummaries(document.ExtractedText);
        var mandatoryCoverage = CalculateMandatoryCoverage(categorySummaries);
        await PersistCategorySummariesAsync(document, categorySummaries, mandatoryCoverage, cancellationToken);

        var structuredFallbackSummary = BuildStructuredSummary(categorySummaries);

        // simple prompt - can be replaced with DB-driven template later
        var prompt = $"Please produce a comprehensive 2-3 page summary of the tender document below. " +
                     "Include an overview of scope, key requirements, timelines, risks, equipment/resources, " +
                     "and any notable clauses that a bid team should be aware of. " +
                     "Preserve these mandatory sections: Purpose/Scope, Key Dates & Deadlines, Eligibility & Qualification Criteria, Technical/Commercial Requirements, Compliance/Legal Clauses, Risks & Red Flags. " +
                     "Write in clear professional language.\n\n" +
                     (document.ExtractedText ?? string.Empty);

        var request = new AIRequest
        {
            UseCase = "TenderDocumentSummary",
            Prompt = prompt,
            Model = "gpt-4o",
            MaxTokens = 3000 // placeholder, may need chunking for very long docs
        };

        var response = await _aiOrchestrator.ExecuteAsync(request, document.TenantId, cancellationToken);
        if (!response.IsSuccess)
        {
            _logger.LogWarning("AI summary generation failed for DocumentId={DocumentId}: {Error}", documentId, response.ErrorMessage);
            analysis.DetailedSummary = structuredFallbackSummary;
            analysis.SummaryGeneratedAt = DateTime.UtcNow;
            analysis.CompletedAt = DateTime.UtcNow;
            analysis.UpdatedAt = DateTime.UtcNow;
            if (isNewAnalysis)
            {
                await _analysisRepository.AddAsync(analysis, cancellationToken);
            }
            else
            {
                await _analysisRepository.UpdateAsync(analysis, cancellationToken);
            }

            await _analysisRepository.SaveAsync(cancellationToken);
            return analysis;
        }

        analysis.DetailedSummary = MergeStructuredAndAiSummary(categorySummaries, response.Content);
        analysis.SummaryGeneratedAt = DateTime.UtcNow;
        analysis.CompletedAt = DateTime.UtcNow;
        analysis.UpdatedAt = DateTime.UtcNow;

        if (isNewAnalysis)
        {
            await _analysisRepository.AddAsync(analysis, cancellationToken);
        }
        else
        {
            await _analysisRepository.UpdateAsync(analysis, cancellationToken);
        }

        await _analysisRepository.SaveAsync(cancellationToken);

        _logger.LogInformation("Tender summary generated for TenderId={TenderId}", analysis.TenderId);
        return analysis;
    }

    private static List<TenderCategorySummaryDto> ExtractCategorySummaries(string? extractedText)
    {
        var source = extractedText ?? string.Empty;
        var lines = source
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => line.Length > 20)
            .Take(10_000)
            .ToList();

        var categorySummaries = new List<TenderCategorySummaryDto>();
        foreach (var (key, title, pattern) in MandatoryCategories)
        {
            var regex = new Regex(pattern, RegexOptions.IgnoreCase);
            var matches = lines.Where(line => regex.IsMatch(line)).Take(8).ToList();

            var summary = matches.Count == 0
                ? "Not found in document extraction."
                : string.Join(" ", matches);

            var confidence = matches.Count == 0
                ? 0.20m
                : Math.Min(0.95m, 0.35m + (matches.Count * 0.08m));

            categorySummaries.Add(new TenderCategorySummaryDto
            {
                CategoryKey = key,
                CategoryTitle = title,
                Summary = summary,
                Confidence = decimal.Round(confidence, 2),
                IsMandatoryCategory = true
            });
        }

        var additional = DetectAdditionalCategories(lines);
        categorySummaries.AddRange(additional);
        return categorySummaries;
    }

    private static IEnumerable<TenderCategorySummaryDto> DetectAdditionalCategories(List<string> lines)
    {
        var extras = new List<(string Key, string Title, string Pattern)>
        {
            ("payment_terms", "Payment Terms", "payment|invoice|advance|milestone payment|bank guarantee"),
            ("delivery_plan", "Delivery & Implementation", "delivery|implementation|rollout|deployment|mobilization"),
            ("support_maintenance", "Support & Maintenance", "support|maintenance|sla|service level|warranty period")
        };

        foreach (var (key, title, pattern) in extras)
        {
            var regex = new Regex(pattern, RegexOptions.IgnoreCase);
            var matches = lines.Where(line => regex.IsMatch(line)).Take(6).ToList();
            if (matches.Count == 0)
            {
                continue;
            }

            yield return new TenderCategorySummaryDto
            {
                CategoryKey = key,
                CategoryTitle = title,
                Summary = string.Join(" ", matches),
                Confidence = decimal.Round(Math.Min(0.90m, 0.40m + (matches.Count * 0.08m)), 2),
                IsMandatoryCategory = false
            };
        }
    }

    private static decimal CalculateMandatoryCoverage(List<TenderCategorySummaryDto> categories)
    {
        var mandatory = categories.Where(c => c.IsMandatoryCategory).ToList();
        if (mandatory.Count == 0)
        {
            return 0m;
        }

        var found = mandatory.Count(c => !string.Equals(c.Summary, "Not found in document extraction.", StringComparison.OrdinalIgnoreCase));
        return decimal.Round((decimal)found / mandatory.Count, 2);
    }

    private static string BuildStructuredSummary(List<TenderCategorySummaryDto> categories)
    {
        var sections = categories.Select(category => $"## {category.CategoryTitle}\n{category.Summary}");
        return string.Join("\n\n", sections);
    }

    private static string MergeStructuredAndAiSummary(List<TenderCategorySummaryDto> categories, string aiContent)
    {
        if (string.IsNullOrWhiteSpace(aiContent))
        {
            return BuildStructuredSummary(categories);
        }

        var structured = BuildStructuredSummary(categories);
        var merged = $"{structured}\n\n## Consolidated Narrative\n{aiContent.Trim()}";
        return merged.Length > 80_000 ? merged[..80_000] : merged;
    }

    private async Task PersistCategorySummariesAsync(
        Document document,
        List<TenderCategorySummaryDto> categorySummaries,
        decimal mandatoryCoverage,
        CancellationToken cancellationToken)
    {
        var metadata = await _dbContext.DocumentMetadata
            .Where(m => m.DocumentId == document.Id && !m.IsDeleted)
            .ToListAsync(cancellationToken);

        UpsertMetadata(metadata, document, CategoryMetadataKey, JsonSerializer.Serialize(categorySummaries));
        UpsertMetadata(metadata, document, CategoryCoverageKey, mandatoryCoverage.ToString("0.00"));

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private void UpsertMetadata(List<DocumentMetadata> items, Document document, string key, string value)
    {
        var existing = items.FirstOrDefault(i => i.Key == key);
        if (existing != null)
        {
            existing.Value = value;
            existing.UpdatedAt = DateTime.UtcNow;
            existing.UpdatedBy = "system";
            return;
        }

        _dbContext.DocumentMetadata.Add(new DocumentMetadata
        {
            Id = Guid.NewGuid(),
            TenantId = document.TenantId,
            DocumentId = document.Id,
            Key = key,
            Value = value,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = "system"
        });
    }
}