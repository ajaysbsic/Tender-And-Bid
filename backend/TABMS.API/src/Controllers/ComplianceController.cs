namespace TABMS.API.Controllers;

using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TABMS.API.Modules.ComplianceEngine.Services;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Exceptions;
using AppValidationException = TABMS.API.Shared.Exceptions.ValidationException;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class ComplianceController : ControllerBase
{
    private readonly IComplianceAssessmentService _complianceAssessmentService;
    private readonly IValidator<AssessComplianceRequest> _assessValidator;

    public ComplianceController(
        IComplianceAssessmentService complianceAssessmentService,
        IValidator<AssessComplianceRequest> assessValidator)
    {
        _complianceAssessmentService = complianceAssessmentService;
        _assessValidator = assessValidator;
    }

    [HttpPost("assess")]
    [ProducesResponseType(typeof(ComplianceAssessmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Assess([FromBody] AssessComplianceRequest request, CancellationToken cancellationToken)
    {
        var validationResult = await _assessValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            throw new AppValidationException(validationResult.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }

        var tenantId = User.FindFirst("TenantId")?.Value ?? throw new InvalidOperationException("TenantId claim not found");
        var userId = User.FindFirst("sub")?.Value ?? "system";

        var result = await _complianceAssessmentService.AssessAsync(request, tenantId, userId, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{tenderId:guid}/latest")]
    [ProducesResponseType(typeof(ComplianceAssessmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetLatest(Guid tenderId, CancellationToken cancellationToken)
    {
        var result = await _complianceAssessmentService.GetLatestByTenderAsync(tenderId, cancellationToken);
        if (result == null)
        {
            throw new EntityNotFoundException("ComplianceAssessment", tenderId.ToString());
        }

        return Ok(result);
    }
}
