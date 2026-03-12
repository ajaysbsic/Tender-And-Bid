using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using TABMS.API.DomainEvents;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Modules.DecisionEngine.Services;
using TABMS.API.Modules.RiskEngine.Services;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Models;
using Xunit;

namespace TABMS.Unit.Tests;

public class DeadlineAwareEnginesTests
{
    [Fact]
    public async Task GenerateRecommendationAsync_UsesNeutralTimeline_WhenDeadlineNotExtracted()
    {
        var tenderId = Guid.NewGuid();
        var tenantId = "tenant-a";
        var userId = "user-a";

        var (dbContext, _) = CreateContext();
        SeedTender(dbContext, tenderId, tenantId, withExtractedDeadline: false);

        var publisher = new Mock<IDomainEventPublisher>();
        var logger = new Mock<ILogger<BidDecisionService>>();
        var service = new BidDecisionService(dbContext, publisher.Object, logger.Object);

        var decision = await service.GenerateRecommendationAsync(tenderId, tenantId, userId, CancellationToken.None);

        var timelineFactor = decision.ScoringFactors!.First(f => f.Factor == "Timeline Feasibility");
        Assert.Equal(55m, timelineFactor.Score);
    }

    [Fact]
    public async Task AssessAsync_AddsOperationalRisk_WhenDeadlineNotExtracted()
    {
        var tenderId = Guid.NewGuid();
        var tenantId = "tenant-b";
        var userId = "user-b";

        var (dbContext, _) = CreateContext();
        SeedTender(dbContext, tenderId, tenantId, withExtractedDeadline: false);

        var publisher = new Mock<IDomainEventPublisher>();
        var logger = new Mock<ILogger<RiskAssessmentService>>();
        var service = new RiskAssessmentService(dbContext, publisher.Object, logger.Object);

        var result = await service.AssessAsync(new AssessRiskRequest { TenderId = tenderId }, tenantId, userId, CancellationToken.None);

        Assert.Contains(result.RiskFactors!, rf => rf.Description.Contains("deadline could not be extracted", StringComparison.OrdinalIgnoreCase));
    }

    private static (TabmsDbContext Context, string DatabaseName) CreateContext()
    {
        var dbName = Guid.NewGuid().ToString();
        var options = new DbContextOptionsBuilder<TabmsDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var httpContextAccessor = new Mock<Microsoft.AspNetCore.Http.IHttpContextAccessor>();
        var dbLogger = new Mock<ILogger<TabmsDbContext>>();
        return (new TabmsDbContext(options, httpContextAccessor.Object, dbLogger.Object), dbName);
    }

    private static void SeedTender(TabmsDbContext dbContext, Guid tenderId, string tenantId, bool withExtractedDeadline)
    {
        var now = DateTime.UtcNow;
        var tender = new Tender
        {
            Id = tenderId,
            TenantId = tenantId,
            ProjectName = "Test Tender",
            TenderDeadline = now.AddDays(30),
            EstimatedBudget = 1_000_000m,
            Status = "New",
            Industry = "IT",
            CountryCode = "SA",
            CreatedAt = now,
            CreatedBy = "seed",
            Documents = new System.Collections.Generic.List<Document>()
        };

        var document = new Document
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            TenderId = tenderId,
            FileName = "tender.pdf",
            FileType = "pdf",
            FileSizeBytes = 10,
            BlobPath = "seed",
            Status = "Parsed",
            ExtractedText = "sample",
            PageCount = 1,
            CreatedAt = now,
            CreatedBy = "seed"
        };

        tender.Documents.Add(document);

        dbContext.Tenders.Add(tender);
        dbContext.Documents.Add(document);

        dbContext.DocumentMetadata.Add(new DocumentMetadata
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            DocumentId = document.Id,
            Key = "DeadlineExtractionStatus",
            Value = withExtractedDeadline ? "Extracted" : "NotFound",
            CreatedAt = now,
            CreatedBy = "seed"
        });

        dbContext.SaveChanges();
    }
}
