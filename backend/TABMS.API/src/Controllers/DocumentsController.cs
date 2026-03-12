namespace TABMS.API.Controllers;

using AutoMapper;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TABMS.API.Infrastructure.Persistence.Repositories;
using TABMS.API.Modules.DocumentIntelligence.Services;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Exceptions;
using TABMS.API.Shared.Models;
using TABMS.API.Modules.TenderAnalysis.Services;
using AppValidationException = TABMS.API.Shared.Exceptions.ValidationException;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class DocumentsController : ControllerBase
{
    private readonly IRepository<Document> _documentRepository;
    private readonly IRepository<Tender> _tenderRepository;
    private readonly IValidator<UploadDocumentRequest> _uploadValidator;
    private readonly IDocumentParsingService _documentParsingService;
    private readonly IMapper _mapper;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<DocumentsController> _logger;
    private readonly ITenderSummaryService _summaryService;

    public DocumentsController(
        IRepository<Document> documentRepository,
        IRepository<Tender> tenderRepository,
        IValidator<UploadDocumentRequest> uploadValidator,
        IDocumentParsingService documentParsingService,
        IMapper mapper,
        IWebHostEnvironment environment,
        ITenderSummaryService summaryService,
        ILogger<DocumentsController> logger)
    {
        _documentRepository = documentRepository;
        _tenderRepository = tenderRepository;
        _uploadValidator = uploadValidator;
        _documentParsingService = documentParsingService;
        _mapper = mapper;
        _environment = environment;
        _summaryService = summaryService;
        _logger = logger;
    }

    [HttpPost("upload")]
    [RequestSizeLimit(1024L * 1024L * 1024L)]
    [RequestFormLimits(MultipartBodyLengthLimit = 1024L * 1024L * 1024L)]
    [ProducesResponseType(typeof(DocumentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Upload([FromForm] UploadDocumentRequest request, CancellationToken cancellationToken)
    {
        var validationResult = await _uploadValidator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            throw new AppValidationException(validationResult.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }

        var tender = await _tenderRepository.GetByIdAsync(request.TenderId, cancellationToken);
        if (tender == null)
        {
            throw new EntityNotFoundException("Tender", request.TenderId.ToString());
        }

        var tenantId = User.FindFirst("TenantId")?.Value ?? throw new InvalidOperationException("TenantId claim not found");
        var userId = User.FindFirst("sub")?.Value ?? "system";

        var storageRoot = Path.Combine(_environment.ContentRootPath, "storage", tenantId, request.TenderId.ToString("N"));
        Directory.CreateDirectory(storageRoot);

        var extension = Path.GetExtension(request.File.FileName);
        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var absolutePath = Path.Combine(storageRoot, storedFileName);

        await using (var stream = System.IO.File.Create(absolutePath))
        {
            await request.File.CopyToAsync(stream, cancellationToken);
        }

        var document = new Document
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            TenderId = request.TenderId,
            FileName = request.File.FileName,
            FileType = extension.TrimStart('.').ToLowerInvariant(),
            FileSizeBytes = request.File.Length,
            BlobPath = absolutePath,
            Status = "Uploaded",
            CreatedAt = DateTime.UtcNow,
            CreatedBy = userId
        };

        await _documentRepository.AddAsync(document, cancellationToken);
        await _documentRepository.SaveAsync(cancellationToken);

        _logger.LogInformation("Document uploaded. DocumentId={DocumentId}, TenderId={TenderId}", document.Id, document.TenderId);

        var dto = _mapper.Map<DocumentDto>(document);
        return CreatedAtAction(nameof(GetById), new { id = document.Id }, dto);
    }

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(DocumentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var document = await _documentRepository.GetByIdAsync(id, cancellationToken);
        if (document == null)
        {
            throw new EntityNotFoundException("Document", id.ToString());
        }

        return Ok(_mapper.Map<DocumentDto>(document));
    }

    [HttpGet("tender/{tenderId}")]
    [ProducesResponseType(typeof(List<DocumentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListByTender(Guid tenderId, CancellationToken cancellationToken)
    {
        var tenantId = User.FindFirst("TenantId")?.Value ?? throw new InvalidOperationException("TenantId claim not found");
        
        // verify tender belongs to user's tenant
        var tender = await _tenderRepository.GetByIdAsync(tenderId, cancellationToken);
        if (tender == null || tender.TenantId != tenantId)
        {
            throw new TABMS.API.Shared.Exceptions.EntityNotFoundException("Tender", tenderId.ToString());
        }

        var documents = await _documentRepository.FindAsync(d => d.TenderId == tenderId && d.TenantId == tenantId, cancellationToken);
        return Ok(_mapper.Map<List<DocumentDto>>(documents));
    }

    [HttpPost("{id}/parse")]
    [ProducesResponseType(typeof(ParsedDocumentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Parse(Guid id, CancellationToken cancellationToken)
    {
        var document = await _documentRepository.GetByIdAsync(id, cancellationToken);
        if (document == null)
        {
            throw new EntityNotFoundException("Document", id.ToString());
        }

        document.Status = "Parsing";
        document.ErrorMessage = null;
        document.UpdatedAt = DateTime.UtcNow;
        document.UpdatedBy = User.FindFirst("sub")?.Value;
        await _documentRepository.UpdateAsync(document, cancellationToken);
        await _documentRepository.SaveAsync(cancellationToken);

        try
        {
            var result = await _documentParsingService.ParseDocumentAsync(id, cancellationToken);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Document parse failed for {DocumentId}", id);
            document.Status = "Failed";
            document.ErrorMessage = ex.Message;
            document.UpdatedAt = DateTime.UtcNow;
            await _documentRepository.UpdateAsync(document, cancellationToken);
            await _documentRepository.SaveAsync(cancellationToken);
            throw;
        }
    }

    [HttpPost("{id}/summarize")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Summarize(Guid id, CancellationToken cancellationToken)
    {
        var document = await _documentRepository.GetByIdAsync(id, cancellationToken);
        if (document == null)
        {
            throw new EntityNotFoundException("Document", id.ToString());
        }

        var analysis = await _summaryService.GenerateSummaryAsync(id, cancellationToken);
        return Ok(new { analysis.DetailedSummary, analysis.SummaryGeneratedAt });
    }}
