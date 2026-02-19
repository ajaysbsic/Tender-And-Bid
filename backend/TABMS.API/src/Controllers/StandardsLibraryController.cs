namespace TABMS.API.Controllers;

using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TABMS.API.Modules.StandardsLibrary.Services;
using TABMS.API.Shared.DTOs;
using AppValidationException = TABMS.API.Shared.Exceptions.ValidationException;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class StandardsLibraryController : ControllerBase
{
    private readonly IStandardsLibraryService _standardsLibraryService;
    private readonly IValidator<StandardsSearchRequest> _searchValidator;

    public StandardsLibraryController(
        IStandardsLibraryService standardsLibraryService,
        IValidator<StandardsSearchRequest> searchValidator)
    {
        _standardsLibraryService = standardsLibraryService;
        _searchValidator = searchValidator;
    }

    [HttpGet]
    [ProducesResponseType(typeof(List<StandardReferenceDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken = default)
    {
        var result = await _standardsLibraryService.GetAllAsync(cancellationToken);
        return Ok(result);
    }

    [HttpGet("{code}")]
    [ProducesResponseType(typeof(StandardReferenceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByCode(string code, CancellationToken cancellationToken = default)
    {
        var decoded = Uri.UnescapeDataString(code);
        var result = await _standardsLibraryService.GetByCodeAsync(decoded, cancellationToken);
        if (result == null)
        {
            return NotFound();
        }

        return Ok(result);
    }

    [HttpPost("search")]
    [ProducesResponseType(typeof(List<StandardReferenceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Search([FromBody] StandardsSearchRequest request, CancellationToken cancellationToken = default)
    {
        var validationResult = await _searchValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            throw new AppValidationException(validationResult.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }

        var result = await _standardsLibraryService.SearchAsync(request, cancellationToken);
        return Ok(result);
    }
}
