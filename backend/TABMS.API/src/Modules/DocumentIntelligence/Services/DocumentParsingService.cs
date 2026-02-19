namespace TABMS.API.Modules.DocumentIntelligence.Services;

using System.Text;
using System.Text.RegularExpressions;
using TABMS.API.DomainEvents;
using TABMS.API.Infrastructure.Persistence;
using TABMS.API.Infrastructure.Persistence.Repositories;
using TABMS.API.Shared.Models;

/// <summary>
/// Document Intelligence Service - Module for document parsing, OCR, and clause extraction.
/// 
/// Responsibilities:
/// - Parse uploaded tender documents (PDF, DOCX, XLSX)
/// - Extract text via OCR if scanned image
/// - Identify and extract contract clauses
/// - Generate embeddings for semantic similarity
/// - Publish DocumentParsedEvent for downstream analysis
/// 
/// Events Published:
/// - DocumentParsedEvent: When document parsing completes
/// 
/// Events Consumed:
/// - (None at MVP)
/// 
/// Phase 1: OCR via Azure Computer Vision API or local library
/// Phase 2: Extract to microservice with message queue trigger
/// </summary>
public interface IDocumentParsingService
{
    /// <summary>
    /// Parse an uploaded document and extract clauses.
    /// </summary>
    Task<ParsedDocumentResult> ParseDocumentAsync(Guid documentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Parse transient in-memory content (used by LOTAM dual-upload and similar flows).
    /// </summary>
    Task<ParsedDocumentResult> ParseTransientDocumentAsync(string fileName, byte[] fileBytes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Extract clauses from parsed document text.
    /// </summary>
    Task<List<ClauseExtractionResult>> ExtractClausesAsync(string documentText, CancellationToken cancellationToken = default);

    /// <summary>
    /// Generate semantic embeddings for clause similarity matching.
    /// </summary>
    Task<float[]> GenerateEmbeddingAsync(string clauseText, CancellationToken cancellationToken = default);
}

internal sealed class MultimodalExtractionResult
{
    public string ExtractedText { get; init; } = string.Empty;
    public List<TableRowExtractionResult> TableRows { get; init; } = new();
    public List<string> SourceTypes { get; init; } = new();
    public bool OcrHookTriggered { get; init; }
    public bool UsedFallback { get; init; }
}

/// <summary>
/// Implementation of DocumentParsingService.
/// </summary>
public class DocumentParsingService : IDocumentParsingService
{
    private readonly IRepository<Document> _documentRepository;
    private readonly IRepository<Clause> _clauseRepository;
    private readonly IDomainEventPublisher _eventPublisher;
    private readonly ILogger<DocumentParsingService> _logger;
    private readonly IWebHostEnvironment _environment;

    public DocumentParsingService(
        IRepository<Document> documentRepository,
        IRepository<Clause> clauseRepository,
        IDomainEventPublisher eventPublisher,
        ILogger<DocumentParsingService> logger,
        IWebHostEnvironment environment)
    {
        _documentRepository = documentRepository;
        _clauseRepository = clauseRepository;
        _eventPublisher = eventPublisher;
        _logger = logger;
        _environment = environment;
    }

    /// <summary>
    /// Parse document: read from blob, extract text, find clauses.
    /// </summary>
    public async Task<ParsedDocumentResult> ParseDocumentAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Starting document parsing for document {DocumentId}", documentId);

            // 1. Get document metadata
            var document = await _documentRepository.GetByIdAsync(documentId);
            if (document == null)
            {
                throw new InvalidOperationException($"Document {documentId} not found");
            }

            // 2. Read file from blob storage (TODO: implement Azure Storage integration)
            if (string.IsNullOrWhiteSpace(document.BlobPath))
            {
                throw new InvalidOperationException("Document blob path not set");
            }

            var fileBytes = await ReadDocumentFromBlobAsync(document.BlobPath);
            _logger.LogDebug("Read {ByteCount} bytes from blob for document {DocumentId}", fileBytes.Length, documentId);

            // 3. Parse using reusable multimodal pipeline (text + table rows + OCR hooks)
            var parsedResult = await ParseTransientDocumentAsync(document.FileName, fileBytes, cancellationToken);
            parsedResult.DocumentId = documentId;

            var extractedText = parsedResult.ExtractedText;
            var clauses = parsedResult.Clauses;

            _logger.LogInformation("Extracted {ClauseCount} clauses from document {DocumentId}", clauses.Count, documentId);

            // 5. Save clauses to database
            var clauseEntities = clauses.Select((c, index) => new Clause
            {
                Id = Guid.NewGuid(),
                DocumentId = documentId,
                TenantId = document.TenantId,
                ClauseText = c.ClauseText,
                Type = c.Type,
                PageNumber = c.PageNumber,
                Importance = c.Importance == "High" ? 0.9 : c.Importance == "Low" ? 0.3 : 0.6,
                CreatedAt = DateTime.UtcNow
            }).ToList();

            foreach (var clause in clauseEntities)
            {
                await _clauseRepository.AddAsync(clause);
            }
            await _clauseRepository.SaveAsync();

            // 6. Update document status
            document.Status = "Parsed";
            document.ExtractedText = extractedText;
            document.PageCount = 10; // TODO: Calculate actual page count based on file type
            document.UpdatedAt = DateTime.UtcNow;
            await _documentRepository.UpdateAsync(document);
            await _documentRepository.SaveAsync();

            // 7. Publish domain event for downstream processing
            var @event = new DocumentParsedEvent
            {
                DocumentId = documentId,
                TenderId = document.TenderId,
                DocumentName = document.FileName!,
                ExtractedText = extractedText,
                TenantId = document.TenantId,
                Metadata = new Dictionary<string, object>
                {
                    ["ClauseCount"] = clauses.Count,
                    ["PageCount"] = document.PageCount,
                    ["SourceTypes"] = parsedResult.SourceTypes,
                    ["TableRowCount"] = parsedResult.TableRowCount,
                    ["OcrHookTriggered"] = parsedResult.OcrHookTriggered,
                    ["UsedFallback"] = parsedResult.UsedFallback,
                    ["ExtractionTimestampUtc"] = DateTime.UtcNow
                }
            };

            await _eventPublisher.PublishAsync(@event, cancellationToken);
            _logger.LogInformation("Published DocumentParsedEvent for document {DocumentId}", documentId);

            return parsedResult;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error parsing document {DocumentId}", documentId);
            throw;
        }
    }

    public async Task<ParsedDocumentResult> ParseTransientDocumentAsync(string fileName, byte[] fileBytes, CancellationToken cancellationToken = default)
    {
        var extraction = await ExtractBestEffortMultimodalAsync(fileName, fileBytes, cancellationToken);
        var extractedText = extraction.ExtractedText;

        _logger.LogInformation(
            "Multimodal extraction complete for file {FileName}. CharCount={CharCount}, TableRows={TableRows}, SourceTypes={SourceTypes}, UsedFallback={UsedFallback}",
            fileName,
            extractedText.Length,
            extraction.TableRows.Count,
            string.Join(',', extraction.SourceTypes),
            extraction.UsedFallback);

        var clauses = await ExtractClausesAsync(extractedText, cancellationToken);
        var tableClauses = await ExtractClausesFromTableRowsAsync(extraction.TableRows, cancellationToken);
        clauses.AddRange(tableClauses);

        clauses = clauses
            .GroupBy(c => $"{c.Type}:{c.ClauseText}", StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .Take(80)
            .ToList();

        return new ParsedDocumentResult
        {
            DocumentId = Guid.Empty,
            ExtractedText = extractedText,
            ClauseCount = clauses.Count,
            Clauses = clauses,
            SourceTypes = extraction.SourceTypes,
            TableRowCount = extraction.TableRows.Count,
            TableRows = extraction.TableRows,
            OcrHookTriggered = extraction.OcrHookTriggered,
            UsedFallback = extraction.UsedFallback
        };
    }

    /// <summary>
    /// Extract clauses from document text.
    /// Uses AI orchestrator to identify contractual obligations via prompting.
    /// </summary>
    public async Task<List<ClauseExtractionResult>> ExtractClausesAsync(string documentText, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Extracting clauses from {CharCount} character document", documentText.Length);
            await Task.CompletedTask;

            var lines = documentText
                .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.Trim())
                .Where(l => l.Length > 20)
                .ToList();

            var keywordPatterns = new (string Type, string Pattern, string Importance)[]
            {
                ("Payment", "payment|invoice|net\\s?\\d+|milestone", "High"),
                ("Penalty", "penalt(y|ies)|liquidated damages|fine", "High"),
                ("Warranty", "warrant(y|ies)|defect liability", "Medium"),
                ("Delivery", "deliver(y|ies)|schedule|timeline|deadline", "Medium"),
                ("Termination", "termination|terminate|breach", "High"),
                ("Liability", "liability|indemnif(y|ication)|hold harmless", "High")
            };

            var clauses = new List<ClauseExtractionResult>();
            foreach (var line in lines)
            {
                foreach (var (type, pattern, importance) in keywordPatterns)
                {
                    if (Regex.IsMatch(line, pattern, RegexOptions.IgnoreCase))
                    {
                        clauses.Add(new ClauseExtractionResult
                        {
                            ClauseText = line,
                            Type = type,
                            Importance = importance,
                            PageNumber = 1,
                            SourceType = "text"
                        });
                        break;
                    }
                }

                if (clauses.Count >= 50)
                {
                    break;
                }
            }

            return clauses;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error extracting clauses");
            throw;
        }
    }

    /// <summary>
    /// Generate semantic embedding for clause.
    /// </summary>
    public async Task<float[]> GenerateEmbeddingAsync(string clauseText, CancellationToken cancellationToken = default)
    {
        try
        {
            await Task.CompletedTask;
            return Array.Empty<float>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating embedding");
            throw;
        }
    }

    #region Helper Methods

    private async Task<MultimodalExtractionResult> ExtractBestEffortMultimodalAsync(string fileName, byte[] fileBytes, CancellationToken cancellationToken)
    {
        await Task.CompletedTask;

        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        var sourceTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tableRows = new List<TableRowExtractionResult>();
        var usedFallback = false;
        var ocrHookTriggered = false;

        string extractedText;
        if (extension == ".pdf")
        {
            extractedText = ExtractTextFromPdf(fileBytes);
            sourceTypes.Add("text");
        }
        else
        {
            extractedText = ExtractTextFromOfficeDocument(fileBytes);
            sourceTypes.Add("text");
        }

        if (LooksUnreadable(extractedText))
        {
            extractedText = string.Empty;
        }

        if (!string.IsNullOrWhiteSpace(extractedText))
        {
            var parsedRows = ParseTableRows(extractedText);
            if (parsedRows.Count > 0)
            {
                sourceTypes.Add("table");
                tableRows.AddRange(parsedRows);
            }
        }

        var isImageLike = extension is ".png" or ".jpg" or ".jpeg" or ".tif" or ".tiff" or ".bmp";
        var shouldTryOcrHook = isImageLike || (extension == ".pdf" && string.IsNullOrWhiteSpace(extractedText));

        if (shouldTryOcrHook)
        {
            ocrHookTriggered = true;
            var ocrText = TryOcrHook(fileBytes, extension);
            if (!string.IsNullOrWhiteSpace(ocrText))
            {
                extractedText = ocrText;
                sourceTypes.Add("ocr");

                var ocrRows = ParseTableRows(ocrText);
                if (ocrRows.Count > 0)
                {
                    sourceTypes.Add("table");
                    tableRows.AddRange(ocrRows);
                }
            }
        }

        if (string.IsNullOrWhiteSpace(extractedText))
        {
            usedFallback = true;
            extractedText = "No readable text extracted. Fallback mode enabled.";
            sourceTypes.Add("fallback");
        }

        return new MultimodalExtractionResult
        {
            ExtractedText = extractedText,
            TableRows = tableRows,
            SourceTypes = sourceTypes.ToList(),
            OcrHookTriggered = ocrHookTriggered,
            UsedFallback = usedFallback
        };
    }

    private async Task<List<ClauseExtractionResult>> ExtractClausesFromTableRowsAsync(List<TableRowExtractionResult> tableRows, CancellationToken cancellationToken)
    {
        if (tableRows.Count == 0)
        {
            return [];
        }

        var tableText = string.Join('\n', tableRows.Select(r => string.Join(" ", r.Cells)));
        var clauses = await ExtractClausesAsync(tableText, cancellationToken);

        foreach (var clause in clauses)
        {
            clause.SourceType = "table";
        }

        return clauses;
    }

    private static List<TableRowExtractionResult> ParseTableRows(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var rows = new List<TableRowExtractionResult>();
        var lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);

        var lineIndex = 0;
        foreach (var line in lines)
        {
            lineIndex++;

            var delimiter = DetectDelimiter(line);
            if (delimiter == null)
            {
                continue;
            }

            var cells = line
                .Split(delimiter.Value)
                .Select(c => c.Trim())
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .ToList();

            if (cells.Count < 2)
            {
                continue;
            }

            rows.Add(new TableRowExtractionResult
            {
                RowNumber = lineIndex,
                Cells = cells,
                SourceType = "table"
            });

            if (rows.Count >= 100)
            {
                break;
            }
        }

        return rows;
    }

    private static char? DetectDelimiter(string line)
    {
        var candidates = new[] { '|', '\t', ';', ',' };
        foreach (var candidate in candidates)
        {
            if (line.Count(ch => ch == candidate) >= 1)
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool LooksUnreadable(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        var printable = text.Count(ch => !char.IsControl(ch) || ch == '\r' || ch == '\n' || ch == '\t');
        var ratio = (double)printable / text.Length;
        return ratio < 0.70;
    }

    private string TryOcrHook(byte[] fileBytes, string extension)
    {
        _logger.LogInformation(
            "OCR hook triggered for extension {Extension} with {ByteCount} bytes. Returning best-effort placeholder output.",
            extension,
            fileBytes.Length);

        return string.Empty;
    }

    /// <summary>
    /// Read document bytes from Azure Blob Storage.
    /// </summary>
    private async Task<byte[]> ReadDocumentFromBlobAsync(string blobPath)
    {
        var resolvedPath = Path.IsPathRooted(blobPath)
            ? blobPath
            : Path.Combine(_environment.ContentRootPath, blobPath);

        if (!File.Exists(resolvedPath))
        {
            throw new FileNotFoundException($"Document file not found at path: {resolvedPath}");
        }

        return await File.ReadAllBytesAsync(resolvedPath);
    }

    /// <summary>
    /// Extract text from PDF file.
    /// </summary>
    private string ExtractTextFromPdf(byte[] fileBytes)
    {
        return Encoding.UTF8.GetString(fileBytes);
    }

    /// <summary>
    /// Extract text from Office documents (DOCX, XLSX).
    /// </summary>
    private string ExtractTextFromOfficeDocument(byte[] fileBytes)
    {
        return Encoding.UTF8.GetString(fileBytes);
    }

    #endregion
}

/// <summary>
/// Result of document parsing operation.
/// </summary>
public class ParsedDocumentResult
{
    public Guid DocumentId { get; set; }
    public string ExtractedText { get; set; } = string.Empty;
    public int ClauseCount { get; set; }
    public List<ClauseExtractionResult> Clauses { get; set; } = new();
    public List<string> SourceTypes { get; set; } = new();
    public int TableRowCount { get; set; }
    public List<TableRowExtractionResult> TableRows { get; set; } = new();
    public bool OcrHookTriggered { get; set; }
    public bool UsedFallback { get; set; }
}

/// <summary>
/// Result of clause extraction.
/// </summary>
public class ClauseExtractionResult
{
    public string ClauseText { get; set; } = string.Empty;
    public string Type { get; set; } = "Unknown"; // "Payment", "Penalty", "Warranty", etc.
    public int PageNumber { get; set; }
    public string Importance { get; set; } = "Medium"; // "High", "Medium", "Low"
    public string SourceType { get; set; } = "text";
    public string? Notes { get; set; }
}

public class TableRowExtractionResult
{
    public int RowNumber { get; set; }
    public List<string> Cells { get; set; } = new();
    public string SourceType { get; set; } = "table";
}
