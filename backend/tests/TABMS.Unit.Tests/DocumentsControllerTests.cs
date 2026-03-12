using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using TABMS.API.Controllers;
using TABMS.API.Modules.DocumentIntelligence.Services;
using TABMS.API.Modules.TenderAnalysis.Services;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Models;
using TABMS.API.Infrastructure.Persistence.Repositories;
using Xunit;

namespace TABMS.Unit.Tests
{
    public class DocumentsControllerTests
    {
        [Fact]
        public async Task Summarize_ReturnsOk_WhenDocumentExists()
        {
            var documentId = Guid.NewGuid();
            var tenancy = "tenant1";
            var document = new Document { Id = documentId, TenantId = tenancy, TenderId = Guid.NewGuid(), FileName = "test.pdf" };
            var documentRepo = new Mock<IRepository<Document>>();
            documentRepo.Setup(r => r.GetByIdAsync(documentId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(document);

            var tendRepo = new Mock<IRepository<Tender>>();
            var uploadValidator = new Mock<FluentValidation.IValidator<UploadDocumentRequest>>();
            var parseService = new Mock<IDocumentParsingService>();
            var mapper = new Mock<AutoMapper.IMapper>();
            var env = new Mock<IWebHostEnvironment>();
            var summaryService = new Mock<ITenderSummaryService>();
            summaryService.Setup(s => s.GenerateSummaryAsync(documentId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new TenderAnalysis { TenantId = tenancy, TenderId = Guid.NewGuid(), DetailedSummary = "sum" });
            var logger = new Mock<Microsoft.Extensions.Logging.ILogger<DocumentsController>>();

            var controller = new DocumentsController(
                documentRepo.Object,
                tendRepo.Object,
                uploadValidator.Object,
                parseService.Object,
                mapper.Object,
                env.Object,
                summaryService.Object,
                logger.Object);

            var result = await controller.Summarize(documentId, CancellationToken.None) as OkObjectResult;
            Assert.NotNull(result);
            Assert.Equal(200, result.StatusCode);
            Assert.Contains("sum", result.Value.ToString());
        }

        [Fact]
        public async Task Summarize_ReturnsNotFound_WhenDocumentMissing()
        {
            var documentId = Guid.NewGuid();
            var documentRepo = new Mock<IRepository<Document>>();
            documentRepo.Setup(r => r.GetByIdAsync(documentId, It.IsAny<CancellationToken>()))
                .ReturnsAsync((Document)null);

            var controller = new DocumentsController(
                documentRepo.Object,
                new Mock<IRepository<Tender>>().Object,
                new Mock<FluentValidation.IValidator<UploadDocumentRequest>>().Object,
                new Mock<IDocumentParsingService>().Object,
                new Mock<AutoMapper.IMapper>().Object,
                new Mock<IWebHostEnvironment>().Object,
                new Mock<ITenderSummaryService>().Object,
                new Mock<Microsoft.Extensions.Logging.ILogger<DocumentsController>>().Object);

            await Assert.ThrowsAsync<TABMS.API.Shared.Exceptions.EntityNotFoundException>(
                () => controller.Summarize(documentId, CancellationToken.None));
        }
    }
}
