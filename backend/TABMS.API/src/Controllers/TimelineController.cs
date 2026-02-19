namespace TABMS.API.Controllers;

using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TABMS.API.Modules.Timeline.Services;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Exceptions;
using AppValidationException = TABMS.API.Shared.Exceptions.ValidationException;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class TimelineController : ControllerBase
{
    private readonly ITimelineService _timelineService;
    private readonly IValidator<CreateTimelineMilestoneRequest> _createValidator;
    private readonly IValidator<UpdateTimelineMilestoneRequest> _updateValidator;

    public TimelineController(
        ITimelineService timelineService,
        IValidator<CreateTimelineMilestoneRequest> createValidator,
        IValidator<UpdateTimelineMilestoneRequest> updateValidator)
    {
        _timelineService = timelineService;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    [HttpPost]
    [ProducesResponseType(typeof(TimelineMilestoneDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateTimelineMilestoneRequest request, CancellationToken cancellationToken)
    {
        var validationResult = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            throw new AppValidationException(validationResult.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }

        var tenantId = User.FindFirst("TenantId")?.Value ?? throw new InvalidOperationException("TenantId claim not found");
        var userId = User.FindFirst("sub")?.Value ?? "system";

        var result = await _timelineService.CreateAsync(request, tenantId, userId, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(TimelineMilestoneDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await _timelineService.GetByIdAsync(id, cancellationToken);
        if (result == null)
        {
            throw new EntityNotFoundException("TimelineMilestone", id.ToString());
        }

        return Ok(result);
    }

    [HttpGet("tender/{tenderId:guid}")]
    [ProducesResponseType(typeof(List<TimelineMilestoneDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByTender(Guid tenderId, CancellationToken cancellationToken)
    {
        var result = await _timelineService.GetByTenderAsync(tenderId, cancellationToken);
        return Ok(result);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(TimelineMilestoneDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateTimelineMilestoneRequest request, CancellationToken cancellationToken)
    {
        var validationResult = await _updateValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            throw new AppValidationException(validationResult.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }

        var userId = User.FindFirst("sub")?.Value ?? "system";
        var result = await _timelineService.UpdateAsync(id, request, userId, cancellationToken);
        if (result == null)
        {
            throw new EntityNotFoundException("TimelineMilestone", id.ToString());
        }

        return Ok(result);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var userId = User.FindFirst("sub")?.Value ?? "system";
        var deleted = await _timelineService.DeleteAsync(id, userId, cancellationToken);
        if (!deleted)
        {
            throw new EntityNotFoundException("TimelineMilestone", id.ToString());
        }

        return NoContent();
    }
}
