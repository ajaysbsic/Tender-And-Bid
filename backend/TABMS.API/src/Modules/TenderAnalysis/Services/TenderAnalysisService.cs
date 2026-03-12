namespace TABMS.API.Modules.TenderAnalysis.Services;

using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Infrastructure.Persistence.Repositories;
using TABMS.API.Shared.Models;

public interface ITenderAnalysisService
{
    Task<TenderAnalysis> AnalyzeDocumentAsync(Guid documentId, CancellationToken cancellationToken = default);
}

public class TenderAnalysisService : ITenderAnalysisService
{
    private readonly IRepository<Document> _documentRepository;
    private readonly IRepository<TenderAnalysis> _analysisRepository;
    private readonly TabmsDbContext _dbContext;
    private readonly ILogger<TenderAnalysisService> _logger;

    public TenderAnalysisService(
        IRepository<Document> documentRepository,
        IRepository<TenderAnalysis> analysisRepository,
        TabmsDbContext dbContext,
        ILogger<TenderAnalysisService> logger)
    {
        _documentRepository = documentRepository;
        _analysisRepository = analysisRepository;
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<TenderAnalysis> AnalyzeDocumentAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        var document = await _documentRepository.GetByIdAsync(documentId, cancellationToken)
            ?? throw new InvalidOperationException($"Document {documentId} not found");

        var scopeSummary = BuildScopeSummary(document.ExtractedText);
        var fitScore = CalculateFitScore(document.ExtractedText);
        var fitAssessment = fitScore >= 75 ? "High" : fitScore >= 50 ? "Medium" : "Low";
        var deadlineExtraction = ExtractTenderDeadline(document.ExtractedText);

        var existing = await _analysisRepository.FirstOrDefaultAsync(a => a.TenderId == document.TenderId, cancellationToken);
        if (existing != null)
        {
            existing.ScopeSummary = scopeSummary;
            existing.FitScore = fitScore;
            existing.FitAssessment = fitAssessment;
            existing.CompletedAt = DateTime.UtcNow;
            existing.UpdatedAt = DateTime.UtcNow;
            await _analysisRepository.UpdateAsync(existing, cancellationToken);
            await PersistDeadlineExtractionMetadataAsync(document, deadlineExtraction, cancellationToken);
            await _analysisRepository.SaveAsync(cancellationToken);

            _logger.LogInformation("Updated tender analysis for TenderId={TenderId}", document.TenderId);
            return existing;
        }

        var analysis = new TenderAnalysis
        {
            Id = Guid.NewGuid(),
            TenantId = document.TenantId,
            TenderId = document.TenderId,
            ScopeSummary = scopeSummary,
            FitScore = fitScore,
            FitAssessment = fitAssessment,
            CompletedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = "system"
        };

        await _analysisRepository.AddAsync(analysis, cancellationToken);
        await PersistDeadlineExtractionMetadataAsync(document, deadlineExtraction, cancellationToken);
        await _analysisRepository.SaveAsync(cancellationToken);

        _logger.LogInformation("Created tender analysis for TenderId={TenderId}", document.TenderId);
        return analysis;
    }

    private static string BuildScopeSummary(string? extractedText)
    {
        if (string.IsNullOrWhiteSpace(extractedText))
        {
            return "No extractable scope found in document.";
        }

        var normalized = extractedText.Replace("\r", " ").Replace("\n", " ").Trim();
        return normalized.Length <= 300 ? normalized : normalized[..300] + "...";
    }

    private static double CalculateFitScore(string? extractedText)
    {
        if (string.IsNullOrWhiteSpace(extractedText))
        {
            return 0;
        }

        var score = 40d;
        var text = extractedText.ToLowerInvariant();

        if (text.Contains("compliance")) score += 15;
        if (text.Contains("delivery") || text.Contains("timeline")) score += 15;
        if (text.Contains("payment") || text.Contains("invoice")) score += 15;
        if (text.Contains("warranty") || text.Contains("liability")) score += 15;

        return Math.Min(score, 100);
    }

    private async Task PersistDeadlineExtractionMetadataAsync(
        Document document,
        DeadlineExtractionResult extraction,
        CancellationToken cancellationToken)
    {
        var metadata = await _dbContext.DocumentMetadata
            .Where(m => m.DocumentId == document.Id && !m.IsDeleted)
            .ToListAsync(cancellationToken);

        UpsertMetadata(metadata, document, "DeadlineExtractionStatus", extraction.Status);
        UpsertMetadata(metadata, document, "ExtractedDeadlineConfidence", extraction.Confidence.ToString("0.00", CultureInfo.InvariantCulture));
        UpsertMetadata(
            metadata,
            document,
            "ExtractedTenderDeadlineUtc",
            extraction.DeadlineUtc?.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty);

        if (extraction.DeadlineUtc.HasValue)
        {
            var tender = await _dbContext.Tenders
                .FirstOrDefaultAsync(t => t.Id == document.TenderId && !t.IsDeleted, cancellationToken);

            if (tender != null)
            {
                tender.TenderDeadline = extraction.DeadlineUtc.Value;
                tender.UpdatedAt = DateTime.UtcNow;
                tender.UpdatedBy = "system";
            }
        }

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

        var created = new DocumentMetadata
        {
            Id = Guid.NewGuid(),
            TenantId = document.TenantId,
            DocumentId = document.Id,
            Key = key,
            Value = value,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = "system"
        };

        items.Add(created);
        _dbContext.DocumentMetadata.Add(created);
    }

    private static DeadlineExtractionResult ExtractTenderDeadline(string? extractedText)
    {
        if (string.IsNullOrWhiteSpace(extractedText))
        {
            return DeadlineExtractionResult.NotFound;
        }

        var lines = extractedText
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => l.Length > 0)
            .Take(1500)
            .ToList();

        var keywordRegex = new Regex("deadline|submission date|bid closing|closing date|last date|due date|proposal due", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        foreach (var line in lines.Where(l => keywordRegex.IsMatch(l)))
        {
            var candidate = ExtractDateFromText(line);
            if (candidate.HasValue)
            {
                return new DeadlineExtractionResult(candidate.Value, 0.90m, "Extracted");
            }
        }

        foreach (var line in lines)
        {
            var candidate = ExtractDateFromText(line);
            if (candidate.HasValue)
            {
                return new DeadlineExtractionResult(candidate.Value, 0.60m, "Extracted");
            }
        }

        return DeadlineExtractionResult.NotFound;
    }

    private static DateTime? ExtractDateFromText(string input)
    {
        var patterns = new[]
        {
            @"\b\d{4}-\d{2}-\d{2}\b",
            @"\b\d{1,2}[/-]\d{1,2}[/-]\d{2,4}\b",
            @"\b\d{1,2}\s+(Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Sept|Oct|Nov|Dec)[a-z]*\s+\d{4}\b",
            @"\b(Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Sept|Oct|Nov|Dec)[a-z]*\s+\d{1,2},\s*\d{4}\b"
        };

        foreach (var pattern in patterns)
        {
            var match = Regex.Match(input, pattern, RegexOptions.IgnoreCase);
            if (!match.Success)
            {
                continue;
            }

            if (TryParseDate(match.Value, out var parsed) && IsReasonableDeadline(parsed))
            {
                return parsed;
            }
        }

        return null;
    }

    private static bool TryParseDate(string raw, out DateTime parsed)
    {
        var formats = new[]
        {
            "yyyy-MM-dd",
            "dd/MM/yyyy",
            "d/M/yyyy",
            "MM/dd/yyyy",
            "M/d/yyyy",
            "dd-MM-yyyy",
            "d-M-yyyy",
            "d MMM yyyy",
            "dd MMM yyyy",
            "d MMMM yyyy",
            "dd MMMM yyyy",
            "MMM d, yyyy",
            "MMMM d, yyyy"
        };

        return DateTime.TryParseExact(raw, formats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out parsed)
            || DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out parsed);
    }

    private static bool IsReasonableDeadline(DateTime date)
    {
        var utc = DateTime.SpecifyKind(date, DateTimeKind.Utc);
        return utc >= DateTime.UtcNow.AddDays(-30) && utc <= DateTime.UtcNow.AddYears(10);
    }

    private readonly record struct DeadlineExtractionResult(DateTime? DeadlineUtc, decimal Confidence, string Status)
    {
        public static DeadlineExtractionResult NotFound => new(null, 0m, "NotFound");
    }
}
