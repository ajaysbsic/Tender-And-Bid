namespace TABMS.API.Controllers;

using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TABMS.API.Modules.CostEstimation.Services;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Exceptions;
using AppValidationException = TABMS.API.Shared.Exceptions.ValidationException;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class CostController : ControllerBase
{
    private readonly ICostEstimationService _costEstimationService;
    private readonly IValidator<EstimateCostRequest> _estimateValidator;

    public CostController(
        ICostEstimationService costEstimationService,
        IValidator<EstimateCostRequest> estimateValidator)
    {
        _costEstimationService = costEstimationService;
        _estimateValidator = estimateValidator;
    }

    [HttpPost("estimate")]
    [ProducesResponseType(typeof(CostSheetDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Estimate([FromBody] EstimateCostRequest request, CancellationToken cancellationToken)
    {
        var validationResult = await _estimateValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            throw new AppValidationException(validationResult.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }

        var tenantId = User.FindFirst("TenantId")?.Value ?? throw new InvalidOperationException("TenantId claim not found");
        var userId = User.FindFirst("sub")?.Value ?? "system";

        var result = await _costEstimationService.EstimateAsync(request, tenantId, userId, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{tenderId:guid}/latest")]
    [ProducesResponseType(typeof(CostSheetDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetLatest(Guid tenderId, CancellationToken cancellationToken)
    {
        var result = await _costEstimationService.GetLatestByTenderAsync(tenderId, cancellationToken);
        if (result == null)
        {
            throw new EntityNotFoundException("CostSheet", tenderId.ToString());
        }

        return Ok(result);
    }
}
