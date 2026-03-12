using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using TABMS.API.AI.AIOrchestration;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Infrastructure.Persistence.Repositories;
using TABMS.API.Modules.TenderAnalysis.Services;
using TABMS.API.Shared.Models;
using Xunit;

namespace TABMS.Unit.Tests
{
    public class TenderSummaryServiceTests
    {
        [Fact]
        public async Task GenerateSummaryAsync_WhenDocumentExists_CallsOrchestratorAndStoresResult()
        {
            // arrange
            var docId = Guid.NewGuid();
            var tenancy = "tenant1";
            var document = new Document
            {
                Id = docId,
                TenantId = tenancy,
                TenderId = Guid.NewGuid(),
                FileName = "test.pdf",
                ExtractedText = "This is the text of the tender."
            };
            var analysis = new TenderAnalysis
            {
                Id = Guid.NewGuid(),
                TenantId = tenancy,
                TenderId = document.TenderId
            };

            var docRepo = new Mock<IRepository<Document>>();
            docRepo.Setup(r => r.GetByIdAsync(docId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(document);

            var analysisRepo = new Mock<IRepository<TenderAnalysis>>();
            analysisRepo.Setup(r => r.FirstOrDefaultAsync(It.IsAny<System.Linq.Expressions.Expression<Func<TenderAnalysis, bool>>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(analysis);
            analysisRepo.Setup(r => r.UpdateAsync(It.IsAny<TenderAnalysis>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((TenderAnalysis ent, CancellationToken _) => ent);
            analysisRepo.Setup(r => r.SaveAsync(It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            var aiResp = new AIResponse { IsSuccess = true, Content = "SUMMARY TEXT" };
            var aiOrch = new Mock<IAIOrchestrator>();
            aiOrch.Setup(a => a.ExecuteAsync(It.IsAny<AIRequest>(), tenancy, It.IsAny<CancellationToken>()))
                .ReturnsAsync(aiResp);

            var logger = new Mock<Microsoft.Extensions.Logging.ILogger<TenderSummaryService>>();

            var options = new DbContextOptionsBuilder<TabmsDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            var httpContextAccessorMock = new Mock<Microsoft.AspNetCore.Http.IHttpContextAccessor>();
            var dbLoggerMock = new Mock<ILogger<TabmsDbContext>>();
            var dbContext = new TabmsDbContext(options, httpContextAccessorMock.Object, dbLoggerMock.Object);
            dbContext.FeatureFlags.Add(new TABMS.API.Shared.Models.FeatureFlag
            {
                Id = Guid.NewGuid(),
                TenantId = tenancy,
                FeatureName = "SummaryGeneration",
                IsEnabled = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = "test"
            });
            dbContext.SaveChanges();

            var service = new TenderSummaryService(docRepo.Object, analysisRepo.Object, aiOrch.Object, logger.Object, dbContext);

            // act
            var result = await service.GenerateSummaryAsync(docId, CancellationToken.None);

            // assert
            Assert.NotNull(result.DetailedSummary);
            Assert.Contains("Purpose/Scope", result.DetailedSummary);
            Assert.Contains("SUMMARY TEXT", result.DetailedSummary);
            Assert.NotNull(result.SummaryGeneratedAt);
            aiOrch.Verify(a => a.ExecuteAsync(It.IsAny<AIRequest>(), tenancy, It.IsAny<CancellationToken>()), Times.Once);
            analysisRepo.Verify(r => r.UpdateAsync(It.IsAny<TenderAnalysis>(), It.IsAny<CancellationToken>()), Times.Once);
            analysisRepo.Verify(r => r.SaveAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task GenerateSummaryAsync_WhenFeatureDisabled_SkipsAIAndReturnsExisting()
        {
            // arrange - similar to above but flag disabled
            var docId = Guid.NewGuid();
            var tenancy = "tenant1";
            var document = new Document
            {
                Id = docId,
                TenantId = tenancy,
                TenderId = Guid.NewGuid(),
                FileName = "test.pdf",
                ExtractedText = "This is the text of the tender."
            };
            var analysis = new TenderAnalysis
            {
                Id = Guid.NewGuid(),
                TenantId = tenancy,
                TenderId = document.TenderId,
                DetailedSummary = "old"
            };

            var docRepo = new Mock<IRepository<Document>>();
            docRepo.Setup(r => r.GetByIdAsync(docId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(document);

            var analysisRepo = new Mock<IRepository<TenderAnalysis>>();
            analysisRepo.Setup(r => r.FirstOrDefaultAsync(It.IsAny<System.Linq.Expressions.Expression<Func<TenderAnalysis, bool>>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(analysis);

            var aiOrch = new Mock<IAIOrchestrator>();

            var logger = new Mock<Microsoft.Extensions.Logging.ILogger<TenderSummaryService>>();

            var options = new DbContextOptionsBuilder<TabmsDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            var httpContextAccessorMock2 = new Mock<Microsoft.AspNetCore.Http.IHttpContextAccessor>();
            var dbLoggerMock2 = new Mock<ILogger<TabmsDbContext>>();
            var dbContext = new TabmsDbContext(options, httpContextAccessorMock2.Object, dbLoggerMock2.Object);
            // add disabled flag
            dbContext.FeatureFlags.Add(new TABMS.API.Shared.Models.FeatureFlag
            {
                Id = Guid.NewGuid(),
                TenantId = tenancy,
                FeatureName = "SummaryGeneration",
                IsEnabled = false,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = "test"
            });
            dbContext.SaveChanges();

            var service = new TenderSummaryService(docRepo.Object, analysisRepo.Object, aiOrch.Object, logger.Object, dbContext);

            // act
            var result = await service.GenerateSummaryAsync(docId, CancellationToken.None);

            // assert
            Assert.Equal("old", result.DetailedSummary);
            aiOrch.Verify(a => a.ExecuteAsync(It.IsAny<AIRequest>(), tenancy, It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GenerateSummaryAsync_PersistsCategoryMetadata_ForDownstreamConsumption()
        {
            var docId = Guid.NewGuid();
            var tenancy = "tenant1";
            var document = new Document
            {
                Id = docId,
                TenantId = tenancy,
                TenderId = Guid.NewGuid(),
                FileName = "sample.pdf",
                ExtractedText = "Purpose of tender is infrastructure upgrade. Submission deadline is 30 March 2026. Eligibility requires ISO certification."
            };

            var analysis = new TenderAnalysis
            {
                Id = Guid.NewGuid(),
                TenantId = tenancy,
                TenderId = document.TenderId
            };

            var docRepo = new Mock<IRepository<Document>>();
            docRepo.Setup(r => r.GetByIdAsync(docId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(document);

            var analysisRepo = new Mock<IRepository<TenderAnalysis>>();
            analysisRepo.Setup(r => r.FirstOrDefaultAsync(It.IsAny<System.Linq.Expressions.Expression<Func<TenderAnalysis, bool>>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(analysis);
            analysisRepo.Setup(r => r.UpdateAsync(It.IsAny<TenderAnalysis>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((TenderAnalysis ent, CancellationToken _) => ent);
            analysisRepo.Setup(r => r.SaveAsync(It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            var aiOrch = new Mock<IAIOrchestrator>();
            aiOrch.Setup(a => a.ExecuteAsync(It.IsAny<AIRequest>(), tenancy, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AIResponse { IsSuccess = true, Content = "narrative" });

            var logger = new Mock<ILogger<TenderSummaryService>>();

            var options = new DbContextOptionsBuilder<TabmsDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            var httpContextAccessorMock = new Mock<Microsoft.AspNetCore.Http.IHttpContextAccessor>();
            var dbLoggerMock = new Mock<ILogger<TabmsDbContext>>();
            var dbContext = new TabmsDbContext(options, httpContextAccessorMock.Object, dbLoggerMock.Object);
            dbContext.FeatureFlags.Add(new FeatureFlag
            {
                Id = Guid.NewGuid(),
                TenantId = tenancy,
                FeatureName = "SummaryGeneration",
                IsEnabled = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = "test"
            });
            dbContext.SaveChanges();

            var service = new TenderSummaryService(docRepo.Object, analysisRepo.Object, aiOrch.Object, logger.Object, dbContext);

            await service.GenerateSummaryAsync(docId, CancellationToken.None);

            var hasCategoryMetadata = await dbContext.DocumentMetadata
                .AnyAsync(m => m.DocumentId == docId && m.Key == "CategorySummariesJson");
            var hasCoverageMetadata = await dbContext.DocumentMetadata
                .AnyAsync(m => m.DocumentId == docId && m.Key == "MandatoryCategoryCoverage");

            Assert.True(hasCategoryMetadata);
            Assert.True(hasCoverageMetadata);
        }
    }
}