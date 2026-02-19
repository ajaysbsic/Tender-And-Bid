namespace TABMS.API.Modules.TenderAnalysis.Services;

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
    private readonly ILogger<TenderAnalysisService> _logger;

    public TenderAnalysisService(
        IRepository<Document> documentRepository,
        IRepository<TenderAnalysis> analysisRepository,
        ILogger<TenderAnalysisService> logger)
    {
        _documentRepository = documentRepository;
        _analysisRepository = analysisRepository;
        _logger = logger;
    }

    public async Task<TenderAnalysis> AnalyzeDocumentAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        var document = await _documentRepository.GetByIdAsync(documentId, cancellationToken)
            ?? throw new InvalidOperationException($"Document {documentId} not found");

        var scopeSummary = BuildScopeSummary(document.ExtractedText);
        var fitScore = CalculateFitScore(document.ExtractedText);
        var fitAssessment = fitScore >= 75 ? "High" : fitScore >= 50 ? "Medium" : "Low";

        var existing = await _analysisRepository.FirstOrDefaultAsync(a => a.TenderId == document.TenderId, cancellationToken);
        if (existing != null)
        {
            existing.ScopeSummary = scopeSummary;
            existing.FitScore = fitScore;
            existing.FitAssessment = fitAssessment;
            existing.CompletedAt = DateTime.UtcNow;
            existing.UpdatedAt = DateTime.UtcNow;
            await _analysisRepository.UpdateAsync(existing, cancellationToken);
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
}
