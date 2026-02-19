namespace TABMS.API.Controllers;

using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TABMS.API.Modules.FeasibilityTracker.Services;
using TABMS.API.Shared.DTOs;
using AppValidationException = TABMS.API.Shared.Exceptions.ValidationException;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class FeasibilityController : ControllerBase
{
    private readonly IFeasibilityTrackerService _feasibilityTrackerService;
    private readonly IValidator<AssessFeasibilityRequest> _assessValidator;

    public FeasibilityController(
        IFeasibilityTrackerService feasibilityTrackerService,
        IValidator<AssessFeasibilityRequest> assessValidator)
    {
        _feasibilityTrackerService = feasibilityTrackerService;
        _assessValidator = assessValidator;
    }

    [HttpPost("assess")]
    [ProducesResponseType(typeof(FeasibilityAssessmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Assess([FromBody] AssessFeasibilityRequest request, CancellationToken cancellationToken)
    {
        var validationResult = await _assessValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            throw new AppValidationException(validationResult.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }

        var result = await _feasibilityTrackerService.AssessAsync(request, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{tenderId:guid}")]
    [ProducesResponseType(typeof(FeasibilityAssessmentDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid tenderId, CancellationToken cancellationToken)
    {
        var result = await _feasibilityTrackerService.AssessAsync(new AssessFeasibilityRequest { TenderId = tenderId }, cancellationToken);
        return Ok(result);
    }
}
