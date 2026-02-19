namespace TABMS.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TABMS.API.Modules.DashboardAnalytics.Services;
using TABMS.API.Shared.DTOs;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class DashboardController : ControllerBase
{
    private readonly IDashboardAnalyticsService _dashboardAnalyticsService;

    public DashboardController(IDashboardAnalyticsService dashboardAnalyticsService)
    {
        _dashboardAnalyticsService = dashboardAnalyticsService;
    }

    [HttpGet("summary")]
    [ProducesResponseType(typeof(DashboardSummaryDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSummary([FromQuery] int recentLimit = 10, CancellationToken cancellationToken = default)
    {
        var result = await _dashboardAnalyticsService.GetSummaryAsync(recentLimit, cancellationToken);
        return Ok(result);
    }

    [HttpGet("recent")]
    [ProducesResponseType(typeof(List<TenderProgressDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRecent([FromQuery] int limit = 10, CancellationToken cancellationToken = default)
    {
        var result = await _dashboardAnalyticsService.GetRecentTendersAsync(limit, cancellationToken);
        return Ok(result);
    }

    [HttpGet("pipeline")]
    [ProducesResponseType(typeof(List<TenderProgressDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPipeline([FromQuery] string? stage = null, CancellationToken cancellationToken = default)
    {
        var result = await _dashboardAnalyticsService.GetPipelineAsync(stage, cancellationToken);
        return Ok(result);
    }
}
