namespace TABMS.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TABMS.API.Modules.Intelligence.Services;
using TABMS.API.Shared.DTOs;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class IntelligenceController : ControllerBase
{
    private readonly IIntelligenceService _intelligenceService;
    private readonly ILOTAMComparisonService _lotamComparisonService;

    public IntelligenceController(IIntelligenceService intelligenceService, ILOTAMComparisonService lotamComparisonService)
    {
        _intelligenceService = intelligenceService;
        _lotamComparisonService = lotamComparisonService;
    }

    [HttpGet("{tenderId:guid}/similar")]
    [ProducesResponseType(typeof(List<SimilarTenderDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSimilar(Guid tenderId, [FromQuery] int top = 5, CancellationToken cancellationToken = default)
    {
        var result = await _intelligenceService.GetSimilarTendersAsync(tenderId, top, cancellationToken);
        return Ok(result);
    }

    [HttpPost("{tenderId:guid}/refresh-similarity")]
    [ProducesResponseType(typeof(List<SimilarTenderDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> RefreshSimilarity(Guid tenderId, [FromQuery] int top = 5, CancellationToken cancellationToken = default)
    {
        var tenantId = User.FindFirst("TenantId")?.Value ?? throw new InvalidOperationException("TenantId claim not found");
        var userId = User.FindFirst("sub")?.Value ?? "system";

        var result = await _intelligenceService.RefreshSimilarityAsync(tenderId, tenantId, userId, top, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{tenderId:guid}/insights")]
    [ProducesResponseType(typeof(TenderIntelligenceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetInsights(Guid tenderId, [FromQuery] int top = 5, CancellationToken cancellationToken = default)
    {
        var result = await _intelligenceService.GetInsightsAsync(tenderId, top, cancellationToken);
        return Ok(result);
    }

    [HttpPost("{tenderId:guid}/lotam/analyze")]
    [ProducesResponseType(typeof(LotamComparisonResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> AnalyzeLotam(Guid tenderId, [FromForm] AnalyzeLotamRequest request, CancellationToken cancellationToken = default)
    {
        var result = await _lotamComparisonService.AnalyzeAsync(tenderId, request, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{tenderId:guid}/lotam/winners")]
    [ProducesResponseType(typeof(List<LotamWinnerDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLotamWinners(Guid tenderId, [FromQuery] int top = 5, CancellationToken cancellationToken = default)
    {
        var result = await _lotamComparisonService.GetTopWinnersAsync(tenderId, top, cancellationToken);
        return Ok(result);
    }
}
