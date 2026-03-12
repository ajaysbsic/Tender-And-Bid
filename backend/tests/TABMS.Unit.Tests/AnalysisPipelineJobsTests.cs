using System;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using TABMS.API.AI.BackgroundJobs;
using TABMS.API.AI.SignalR;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Modules.DocumentIntelligence.Services;
using TABMS.API.Modules.TenderAnalysis.Services;
using TABMS.API.Shared.Models;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace TABMS.Unit.Tests
{
    public class AnalysisPipelineJobsTests
    {
        [Fact]
        public async Task DocumentPipelineJob_NewAnalysis_CreatesAnalysisAndRequestsSummary()
        {
            // arrange
            var options = new DbContextOptionsBuilder<TabmsDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            var httpContextAccessorMock = new Mock<Microsoft.AspNetCore.Http.IHttpContextAccessor>();
            var dbLoggerMock = new Mock<ILogger<TabmsDbContext>>();
            using var context = new TabmsDbContext(options, httpContextAccessorMock.Object, dbLoggerMock.Object);
            var tenderId = Guid.NewGuid();
            var tenantId = "tenant1";
            var userId = "user1";

            context.Tenders.Add(new TABMS.API.Shared.Models.Tender
            {
                Id = tenderId,
                TenantId = tenantId,
                ProjectName = "TestProject",
                Status = "New",
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            });
            await context.SaveChangesAsync();

            var bgClient = new Mock<IBackgroundJobClient>();
            // no need to setup Enqueue since it's an extension method and we don't verify it
            var notifier = new Mock<IJobStatusNotifier>();
            var logger = new Mock<ILogger<DocumentPipelineJob>>();
            var summarySvc = new Mock<ITenderSummaryService>();
            var parserSvc = new Mock<IDocumentParsingService>();
            // pipeline job will query for documents; configure context accordingly later
            summarySvc.Setup(s => s.GenerateSummaryAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new TenderAnalysis { TenantId = tenantId, TenderId = tenderId });

            parserSvc.Setup(p => p.ParseDocumentAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .Returns<Guid, CancellationToken>((documentId, _) =>
                {
                    var parsedDoc = context.Documents.First(d => d.Id == documentId);
                    parsedDoc.Status = "Parsed";
                    parsedDoc.BlobPath = "seed";
                    parsedDoc.UpdatedAt = DateTime.UtcNow;

                    return Task.FromResult(new ParsedDocumentResult
                    {
                        DocumentId = documentId,
                        ExtractedText = "parsed",
                        ClauseCount = 1,
                        Clauses = new System.Collections.Generic.List<ClauseExtractionResult>(),
                        SourceTypes = new System.Collections.Generic.List<string> { "text" },
                        TableRowCount = 0,
                        TableRows = new System.Collections.Generic.List<TableRowExtractionResult>(),
                        OcrHookTriggered = false,
                        UsedFallback = false
                    });
                });

            var job = new DocumentPipelineJob(context, bgClient.Object, notifier.Object, logger.Object, summarySvc.Object, parserSvc.Object);

            // add a document for the tender so summary call has an ID
            context.Documents.Add(new TABMS.API.Shared.Models.Document
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                TenderId = tenderId,
                FileName = "doc.pdf",
                Status = "Uploaded",
                BlobPath = "seed",
                CreatedAt = DateTime.UtcNow
            });
            await context.SaveChangesAsync();

            // act
            await job.ExecuteAsync(tenderId, tenantId, userId, "corr", CancellationToken.None);

            // assert
            var analysis = await context.TenderAnalyses.FirstOrDefaultAsync(a => a.TenderId == tenderId);
            Assert.NotNull(analysis);
            Assert.Equal("Auto-generated document summary placeholder", analysis.ScopeSummary);
            Assert.Null(analysis.DetailedSummary);
            summarySvc.Verify(s => s.GenerateSummaryAsync(It.Is<Guid>(id => id != Guid.Empty), It.IsAny<CancellationToken>()), Times.Once);

            var tender = await context.Tenders.FindAsync(tenderId);
            Assert.Equal("Analyzing", tender.Status);
        }
    }
}
