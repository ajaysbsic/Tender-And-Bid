using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Moq;
using TABMS.API.Controllers;
using TABMS.API.Modules.TenderAnalysis.Services;
using TABMS.API.Shared.DTOs;
using Xunit;

namespace TABMS.Unit.Tests
{
    public class TenderAnalysisControllerTests
    {
        [Fact]
        public async Task GetLatest_ReturnsOk_WhenAnalysisExists()
        {
            var tenderId = Guid.NewGuid();
            var dto = new TenderAnalysisDto { TenderId = tenderId, FitScore = 50 };
            var workflow = new Mock<IAnalysisWorkflowService>();
            workflow.Setup(w => w.GetLatestAnalysisAsync(tenderId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(dto);
            var pdfService = new Mock<ITenderSummaryPdfService>();

            var controller = new TenderAnalysisController(workflow.Object, pdfService.Object);
            var result = await controller.GetLatest(tenderId, CancellationToken.None) as OkObjectResult;
            Assert.NotNull(result);
            Assert.Equal(200, result.StatusCode);
            Assert.Equal(dto, result.Value);
        }

        [Fact]
        public async Task GetSummary_ReturnsSummaryObject_WhenAnalysisExists()
        {
            var tenderId = Guid.NewGuid();
            var dto = new TenderAnalysisDto { TenderId = tenderId, DetailedSummary = "hello" };
            var workflow = new Mock<IAnalysisWorkflowService>();
            workflow.Setup(w => w.GetLatestAnalysisAsync(tenderId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(dto);
            var pdfService = new Mock<ITenderSummaryPdfService>();

            var controller = new TenderAnalysisController(workflow.Object, pdfService.Object);
            var result = await controller.GetSummary(tenderId, CancellationToken.None) as OkObjectResult;
            Assert.NotNull(result);
            Assert.Equal(200, result.StatusCode);
            Assert.Contains("hello", result.Value.ToString());
        }

        [Fact]
        public async Task DownloadSummary_ReturnsFile_WhenSummaryExists()
        {
            var tenderId = Guid.NewGuid();
            var dto = new TenderAnalysisDto { TenderId = tenderId, DetailedSummary = "full content" };
            var workflow = new Mock<IAnalysisWorkflowService>();
            workflow.Setup(w => w.GetLatestAnalysisAsync(tenderId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(dto);
            var pdfBytes = System.Text.Encoding.UTF8.GetBytes("%PDF-1.4 test");
            var pdfService = new Mock<ITenderSummaryPdfService>();
            pdfService.Setup(p => p.GeneratePdf(tenderId, It.IsAny<TenderAnalysisDto>(), It.IsAny<int>()))
                .Returns(pdfBytes);

            var controller = new TenderAnalysisController(workflow.Object, pdfService.Object);
            var result = await controller.DownloadSummary(tenderId, CancellationToken.None);
            var fileResult = Assert.IsType<FileContentResult>(result);
            Assert.Equal("application/pdf", fileResult.ContentType);
            Assert.Equal(pdfBytes, fileResult.FileContents);
        }    }
}