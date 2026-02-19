namespace TABMS.API.Controllers;

using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TABMS.API.Modules.DecisionEngine.Services;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Exceptions;
using AppValidationException = TABMS.API.Shared.Exceptions.ValidationException;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class BidDecisionController : ControllerBase
{
    private readonly IBidDecisionService _bidDecisionService;
    private readonly IValidator<MakeBidDecisionRequest> _makeDecisionValidator;

    public BidDecisionController(
        IBidDecisionService bidDecisionService,
        IValidator<MakeBidDecisionRequest> makeDecisionValidator)
    {
        _bidDecisionService = bidDecisionService;
        _makeDecisionValidator = makeDecisionValidator;
    }

    [HttpPost("make")]
    [ProducesResponseType(typeof(BidDecisionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> MakeDecision([FromBody] MakeBidDecisionRequest request, CancellationToken cancellationToken)
    {
        var validationResult = await _makeDecisionValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            throw new AppValidationException(validationResult.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }

        var tenantId = User.FindFirst("TenantId")?.Value ?? throw new InvalidOperationException("TenantId claim not found");
        var userId = User.FindFirst("sub")?.Value ?? "system";

        var result = await _bidDecisionService.MakeDecisionAsync(request, tenantId, userId, cancellationToken);
        return Ok(result);
    }

    [HttpPost("auto/{tenderId:guid}")]
    [ProducesResponseType(typeof(BidDecisionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AutoDecision(Guid tenderId, CancellationToken cancellationToken)
    {
        var tenantId = User.FindFirst("TenantId")?.Value ?? throw new InvalidOperationException("TenantId claim not found");
        var userId = User.FindFirst("sub")?.Value ?? "system";

        var result = await _bidDecisionService.GenerateRecommendationAsync(tenderId, tenantId, userId, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{tenderId:guid}/latest")]
    [ProducesResponseType(typeof(BidDecisionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetLatest(Guid tenderId, CancellationToken cancellationToken)
    {
        var result = await _bidDecisionService.GetLatestByTenderAsync(tenderId, cancellationToken);
        if (result == null)
        {
            throw new EntityNotFoundException("BidDecision", tenderId.ToString());
        }

        return Ok(result);
    }
}
