namespace TABMS.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TABMS.API.Modules.TenderAnalysis.Services;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Exceptions;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class TenderAnalysisController : ControllerBase
{
    private readonly IAnalysisWorkflowService _analysisWorkflowService;

    public TenderAnalysisController(IAnalysisWorkflowService analysisWorkflowService)
    {
        _analysisWorkflowService = analysisWorkflowService;
    }

    [HttpPost("{tenderId:guid}/run")]
    [ProducesResponseType(typeof(FullAnalysisRunResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunFullAnalysis(Guid tenderId, CancellationToken cancellationToken)
    {
        var tenantId = User.FindFirst("TenantId")?.Value ?? throw new InvalidOperationException("TenantId claim not found");
        var userId = User.FindFirst("sub")?.Value ?? "system";

        try
        {
            var result = await _analysisWorkflowService.RunFullAnalysisAsync(tenderId, tenantId, userId, cancellationToken);
            return Ok(result);
        }
        catch (InvalidOperationException)
        {
            throw new EntityNotFoundException("Tender", tenderId.ToString());
        }
    }

    [HttpGet("{tenderId:guid}")]
    [ProducesResponseType(typeof(TenderAnalysisDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetLatest(Guid tenderId, CancellationToken cancellationToken)
    {
        var result = await _analysisWorkflowService.GetLatestAnalysisAsync(tenderId, cancellationToken);
        if (result == null)
        {
            throw new EntityNotFoundException("TenderAnalysis", tenderId.ToString());
        }

        return Ok(result);
    }
}
