namespace TABMS.API.AI.BackgroundJobs;

using Hangfire;
using Microsoft.EntityFrameworkCore;
using TABMS.API.AI.SignalR;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Shared.Models;

public interface IAnalysisPipelineJobService
{
    string EnqueueTenderAnalysis(Guid tenderId, string tenantId, string userId);
}

public class AnalysisPipelineJobService : IAnalysisPipelineJobService
{
    private readonly IBackgroundJobClient _backgroundJobClient;

    public AnalysisPipelineJobService(IBackgroundJobClient backgroundJobClient)
    {
        _backgroundJobClient = backgroundJobClient;
    }

    public string EnqueueTenderAnalysis(Guid tenderId, string tenantId, string userId)
    {
        var correlationId = Guid.NewGuid().ToString("N");
        return _backgroundJobClient.Enqueue<DocumentPipelineJob>(j =>
            j.ExecuteAsync(tenderId, tenantId, userId, correlationId, CancellationToken.None));
    }
}

public class DocumentPipelineJob
{
    private readonly TabmsDbContext _dbContext;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IJobStatusNotifier _notifier;
    private readonly ILogger<DocumentPipelineJob> _logger;

    public DocumentPipelineJob(
        TabmsDbContext dbContext,
        IBackgroundJobClient backgroundJobClient,
        IJobStatusNotifier notifier,
        ILogger<DocumentPipelineJob> logger)
    {
        _dbContext = dbContext;
        _backgroundJobClient = backgroundJobClient;
        _notifier = notifier;
        _logger = logger;
    }

    [AutomaticRetry(Attempts = 1)]
    public async Task ExecuteAsync(Guid tenderId, string tenantId, string userId, string correlationId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Document pipeline started for tender {TenderId}, correlation {CorrelationId}", tenderId, correlationId);

        var tender = await _dbContext.Tenders
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Id == tenderId && t.TenantId == tenantId && !t.IsDeleted, cancellationToken);

        if (tender == null)
        {
            _logger.LogWarning("Tender not found for pipeline. TenderId: {TenderId}, TenantId: {TenantId}", tenderId, tenantId);
            return;
        }

        tender.Status = "Analyzing";
        tender.UpdatedAt = DateTime.UtcNow;
        tender.UpdatedBy = userId;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _notifier.NotifyTenderStageAsync(tenderId, "DocumentParsing", "Running", "Document analysis started", 10, cancellationToken);
        await Task.Delay(TimeSpan.FromMilliseconds(300), cancellationToken);

        var analysis = await _dbContext.TenderAnalyses
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.TenderId == tenderId && a.TenantId == tenantId && !a.IsDeleted, cancellationToken);

        if (analysis == null)
        {
            analysis = new TenderAnalysis
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                TenderId = tenderId,
                ScopeSummary = "Auto-generated document summary placeholder",
                FitScore = 75,
                FitAssessment = "Medium",
                CompletedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };
            await _dbContext.TenderAnalyses.AddAsync(analysis, cancellationToken);
        }
        else
        {
            analysis.ScopeSummary = "Auto-updated document summary placeholder";
            analysis.CompletedAt = DateTime.UtcNow;
            analysis.UpdatedAt = DateTime.UtcNow;
            analysis.UpdatedBy = userId;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _notifier.NotifyTenderStageAsync(tenderId, "DocumentParsing", "Completed", "Document analysis completed", 35, cancellationToken);

        _backgroundJobClient.Enqueue<ComplianceAssessmentJob>(j =>
            j.ExecuteAsync(tenderId, tenantId, userId, correlationId, CancellationToken.None));
    }
}

public class ComplianceAssessmentJob
{
    private readonly TabmsDbContext _dbContext;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IJobStatusNotifier _notifier;

    public ComplianceAssessmentJob(TabmsDbContext dbContext, IBackgroundJobClient backgroundJobClient, IJobStatusNotifier notifier)
    {
        _dbContext = dbContext;
        _backgroundJobClient = backgroundJobClient;
        _notifier = notifier;
    }

    [AutomaticRetry(Attempts = 1)]
    public async Task ExecuteAsync(Guid tenderId, string tenantId, string userId, string correlationId, CancellationToken cancellationToken)
    {
        await _notifier.NotifyTenderStageAsync(tenderId, "Compliance", "Running", "Compliance assessment started", 45, cancellationToken);

        var compliance = await _dbContext.ComplianceAssessments
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.TenderId == tenderId && c.TenantId == tenantId && !c.IsDeleted, cancellationToken);

        if (compliance == null)
        {
            compliance = new ComplianceAssessment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                TenderId = tenderId,
                RuleSet = "DEFAULT",
                ComplianceScore = 82,
                IsCompliant = true,
                DeviationCount = 0,
                CompletedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };
            await _dbContext.ComplianceAssessments.AddAsync(compliance, cancellationToken);
        }
        else
        {
            compliance.ComplianceScore = 82;
            compliance.IsCompliant = true;
            compliance.DeviationCount = 0;
            compliance.CompletedAt = DateTime.UtcNow;
            compliance.UpdatedAt = DateTime.UtcNow;
            compliance.UpdatedBy = userId;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await _notifier.NotifyTenderStageAsync(tenderId, "Compliance", "Completed", "Compliance assessment completed", 65, cancellationToken);

        _backgroundJobClient.Enqueue<RiskAssessmentJob>(j =>
            j.ExecuteAsync(tenderId, tenantId, userId, correlationId, CancellationToken.None));
    }
}

public class RiskAssessmentJob
{
    private readonly TabmsDbContext _dbContext;
    private readonly IJobStatusNotifier _notifier;

    public RiskAssessmentJob(TabmsDbContext dbContext, IJobStatusNotifier notifier)
    {
        _dbContext = dbContext;
        _notifier = notifier;
    }

    [AutomaticRetry(Attempts = 1)]
    public async Task ExecuteAsync(Guid tenderId, string tenantId, string userId, string correlationId, CancellationToken cancellationToken)
    {
        await _notifier.NotifyTenderStageAsync(tenderId, "RiskAssessment", "Running", "Risk assessment started", 75, cancellationToken);

        var risk = await _dbContext.RiskAssessments
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.TenderId == tenderId && r.TenantId == tenantId && !r.IsDeleted, cancellationToken);

        if (risk == null)
        {
            risk = new RiskAssessment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                TenderId = tenderId,
                OverallRiskScore = 41,
                RiskLevel = "Medium",
                IdentifiedRiskCount = 3,
                CompletedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };
            await _dbContext.RiskAssessments.AddAsync(risk, cancellationToken);
        }
        else
        {
            risk.OverallRiskScore = 41;
            risk.RiskLevel = "Medium";
            risk.IdentifiedRiskCount = 3;
            risk.CompletedAt = DateTime.UtcNow;
            risk.UpdatedAt = DateTime.UtcNow;
            risk.UpdatedBy = userId;
        }

        var tender = await _dbContext.Tenders
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Id == tenderId && t.TenantId == tenantId && !t.IsDeleted, cancellationToken);

        if (tender != null)
        {
            tender.Status = "BidDecided";
            tender.UpdatedAt = DateTime.UtcNow;
            tender.UpdatedBy = userId;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await _notifier.NotifyTenderStageAsync(tenderId, "RiskAssessment", "Completed", "Risk assessment completed", 100, cancellationToken);
    }
}
