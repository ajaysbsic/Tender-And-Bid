namespace TABMS.API.Controllers;

using AutoMapper;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using TABMS.API.AI.BackgroundJobs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TABMS.API.Infrastructure.Persistence.Repositories;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Exceptions;
using TABMS.API.Shared.Models;
using TABMS.API.Infrastructure.Persistence;
using AppValidationException = TABMS.API.Shared.Exceptions.ValidationException;

/// <summary>
/// REST API controller for Tender management.
/// 
/// Routes:
/// - GET /api/tenders - List all tenders (paginated)
/// - GET /api/tenders/{id} - Get tender details
/// - POST /api/tenders - Create new tender
/// - PUT /api/tenders/{id} - Update tender
/// - DELETE /api/tenders/{id} - Delete tender (soft delete)
/// - GET /api/tenders/{id}/progress - Get tender analysis progress
/// 
/// Security: Requires JWT authentication, tenant ID in token
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class TendersController : ControllerBase
{
    private readonly IRepository<Tender> _tenderRepository;
    private readonly IMapper _mapper;
    private readonly IValidator<CreateTenderRequest> _createValidator;
    private readonly IValidator<UpdateTenderRequest> _updateValidator;
    private readonly IAnalysisPipelineJobService _analysisPipelineJobService;
    private readonly ILogger<TendersController> _logger;

    public TendersController(
        IRepository<Tender> tenderRepository,
        IMapper mapper,
        IValidator<CreateTenderRequest> createValidator,
        IValidator<UpdateTenderRequest> updateValidator,
        IAnalysisPipelineJobService analysisPipelineJobService,
        ILogger<TendersController> logger)
    {
        _tenderRepository = tenderRepository;
        _mapper = mapper;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _analysisPipelineJobService = analysisPipelineJobService;
        _logger = logger;
    }

    /// <summary>
    /// Get all tenders with pagination support.
    /// </summary>
    /// <param name="pageNumber">Page number (1-based)</param>
    /// <param name="pageSize">Items per page</param>
    /// <param name="status">Filter by tender status</param>
    /// <returns>Paginated list of tenders</returns>
    [HttpGet]
    [ProducesResponseType(typeof(PaginatedResponse<TenderDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenders(int pageNumber = 1, int pageSize = 10, string? status = null)
    {
        try
        {
            _logger.LogInformation("Getting tenders page {PageNumber}, size {PageSize}, status filter: {Status}", pageNumber, pageSize, status);

            // Build query with optional status filter
            var query = _tenderRepository.GetQueryable();
            if (!string.IsNullOrEmpty(status))
            {
                query = query.Where(t => t.Status == status);
            }

            // Get paginated results
            var (total, tenders) = await _tenderRepository.PaginateAsync(query, pageNumber, pageSize);
            var tenderDtos = _mapper.Map<List<TenderDto>>(tenders);

            return Ok(new PaginatedResponse<TenderDto>
            {
                Data = tenderDtos,
                Total = total,
                PageNumber = pageNumber,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(total / (double)pageSize)
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving tenders");
            throw;
        }
    }

    /// <summary>
    /// Get tender by ID.
    /// </summary>
    /// <param name="id">Tender ID</param>
    /// <returns>Tender details</returns>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(TenderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTender(Guid id)
    {
        try
        {
            _logger.LogInformation("Getting tender {TenderId}", id);

            var tender = await _tenderRepository.GetByIdAsync(id);
            if (tender == null)
            {
                throw new EntityNotFoundException("Tender", id.ToString());
            }

            var tenderDto = _mapper.Map<TenderDto>(tender);
            return Ok(tenderDto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving tender {TenderId}", id);
            throw;
        }
    }

    /// <summary>
    /// Create a new tender.
    /// </summary>
    /// <param name="request">Tender creation request</param>
    /// <returns>Created tender details</returns>
    [HttpPost]
    [ProducesResponseType(typeof(TenderDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateTender([FromBody] CreateTenderRequest request)
    {
        try
        {
            _logger.LogInformation("Creating new tender: {ProjectName}", request.ProjectName);

            var tenantId = User.FindFirst("TenantId")?.Value ?? throw new InvalidOperationException("TenantId claim not found");

            // Validate request using FluentValidation
            var validationResult = await _createValidator.ValidateAsync(request);
            if (!validationResult.IsValid)
            {
                throw new AppValidationException(validationResult.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(
                        g => g.Key,
                        g => g.Select(e => e.ErrorMessage).ToArray()
                    ));
            }

            // Map request to entity
            var tender = _mapper.Map<Tender>(request);
            tender.Id = Guid.NewGuid();
            tender.CreatedAt = DateTime.UtcNow;
            tender.TenantId = tenantId;
            tender.TenderDeadline = request.TenderDeadline ?? DateTime.UtcNow.AddDays(30);

            // Set current user as creator
            var userId = User.FindFirst("sub")?.Value;
            tender.CreatedBy = userId ?? "system";

            if (!request.TenderDeadline.HasValue)
            {
                _logger.LogInformation("Tender deadline not provided for {TenderId}. Placeholder deadline was set pending AI extraction.", tender.Id);
            }

            // Save to database
            await _tenderRepository.AddAsync(tender);
            await _tenderRepository.SaveAsync();

            _logger.LogInformation("Tender created successfully: {TenderId}", tender.Id);

            var tenderDto = _mapper.Map<TenderDto>(tender);
            return CreatedAtAction(nameof(GetTender), new { id = tender.Id }, tenderDto);
        }
        catch (AppValidationException ex)
        {
            _logger.LogWarning(ex, "Validation failed for create tender request");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating tender");
            throw;
        }
    }

    /// <summary>
    /// Update an existing tender.
    /// </summary>
    /// <param name="id">Tender ID</param>
    /// <param name="request">Tender update request</param>
    /// <returns>Updated tender details</returns>
    [HttpPut("{id}")]
    [ProducesResponseType(typeof(TenderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateTender(Guid id, [FromBody] UpdateTenderRequest request)
    {
        try
        {
            _logger.LogInformation("Updating tender {TenderId}", id);

            // Validate request
            var validationResult = await _updateValidator.ValidateAsync(request);
            if (!validationResult.IsValid)
            {
                throw new AppValidationException(validationResult.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(
                        g => g.Key,
                        g => g.Select(e => e.ErrorMessage).ToArray()
                    ));
            }

            // Get existing tender
            var tender = await _tenderRepository.GetByIdAsync(id);
            if (tender == null)
            {
                throw new EntityNotFoundException("Tender", id.ToString());
            }

            // Map changes to entity (only updates non-null fields)
            _mapper.Map(request, tender);
            tender.UpdatedAt = DateTime.UtcNow;
            tender.UpdatedBy = User.FindFirst("sub")?.Value;

            // Save changes
            await _tenderRepository.UpdateAsync(tender);
            await _tenderRepository.SaveAsync();

            _logger.LogInformation("Tender updated successfully: {TenderId}", id);

            var tenderDto = _mapper.Map<TenderDto>(tender);
            return Ok(tenderDto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating tender {TenderId}", id);
            throw;
        }
    }

    /// <summary>
    /// Delete a tender (soft delete).
    /// </summary>
    /// <param name="id">Tender ID</param>
    /// <returns>No content</returns>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteTender(Guid id)
    {
        try
        {
            _logger.LogInformation("Deleting tender {TenderId}", id);

            var tender = await _tenderRepository.GetByIdAsync(id);
            if (tender == null)
            {
                throw new EntityNotFoundException("Tender", id.ToString());
            }

            // Soft delete (repository handles conversion)
            await _tenderRepository.RemoveAsync(tender);
            await _tenderRepository.SaveAsync();

            _logger.LogInformation("Tender deleted successfully: {TenderId}", id);

            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting tender {TenderId}", id);
            throw;
        }
    }

    /// <summary>
    /// Get tender analysis progress indicator.
    /// Shows completion percentage across analysis pipeline stages.
    /// </summary>
    /// <param name="id">Tender ID</param>
    /// <returns>Tender progress details</returns>
    [HttpGet("{id}/progress")]
    [ProducesResponseType(typeof(TenderProgressDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenderProgress(Guid id)
    {
        try
        {
            _logger.LogInformation("Getting tender progress for {TenderId}", id);

            // Must include Documents navigation property for progress calculation
            var tender = await _tenderRepository.GetQueryable()
                .Include(t => t.Documents)
                .Include(t => t.ComplianceAssessments)
                .Include(t => t.CostSheets)
                .Include(t => t.RiskAssessments)
                .Include(t => t.BidDecisions)
                .FirstOrDefaultAsync(t => t.Id == id);
                
            if (tender == null)
            {
                throw new EntityNotFoundException("Tender", id.ToString());
            }

            var progressDto = _mapper.Map<TenderProgressDto>(tender);
            return Ok(progressDto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving tender progress {TenderId}", id);
            throw;
        }
    }

    [HttpPost("{id}/analyze")]
    [ProducesResponseType(typeof(JobTriggerResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AnalyzeTender(Guid id)
    {
        var tender = await _tenderRepository.GetByIdAsync(id);
        if (tender == null)
        {
            throw new EntityNotFoundException("Tender", id.ToString());
        }

        var tenantId = User.FindFirst("TenantId")?.Value ?? throw new InvalidOperationException("TenantId claim not found");
        var userId = User.FindFirst("sub")?.Value ?? "system";

        var jobId = _analysisPipelineJobService.EnqueueTenderAnalysis(id, tenantId, userId);
        return Accepted(new JobTriggerResponse
        {
            JobId = jobId,
            TenderId = id,
            Status = "Queued"
        });
    }
}

/// <summary>
/// Helper DTO for paginated responses.
/// </summary>
/// <typeparam name="T">Type of items in page</typeparam>
public class PaginatedResponse<T>
{
    public List<T> Data { get; set; } = new();
    public int Total { get; set; }
    public int PageNumber { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasNextPage => PageNumber < TotalPages;

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasPreviousPage => PageNumber > 1;
}
