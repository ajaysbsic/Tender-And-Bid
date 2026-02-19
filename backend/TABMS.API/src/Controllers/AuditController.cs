namespace TABMS.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TABMS.API.Modules.Audit.Services;
using TABMS.API.Shared.DTOs;
using TABMS.API.Shared.Exceptions;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class AuditController : ControllerBase
{
    private readonly IAuditService _auditService;

    public AuditController(IAuditService auditService)
    {
        _auditService = auditService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(List<AuditLogDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get([FromQuery] int take = 100, [FromQuery] string? eventType = null, [FromQuery] string? entityType = null, CancellationToken cancellationToken = default)
    {
        var result = await _auditService.GetLogsAsync(take, eventType, entityType, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(AuditLogDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        var result = await _auditService.GetByIdAsync(id, cancellationToken);
        if (result == null)
        {
            throw new EntityNotFoundException("AuditLog", id.ToString());
        }

        return Ok(result);
    }
}
