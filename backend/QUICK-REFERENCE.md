# TABMS Backend - Quick Reference

## 🚀 Quick Start

```bash
# 1. Navigate to project
cd backend/TABMS.API/src

# 2. Install dependencies
dotnet restore

# 3. Create database
dotnet ef database update

# 4. Run API
dotnet run --launch-profile https

# 5. Open http://localhost:7001/swagger
```

---

## 📁 Adding a New Feature

### 1. Add Domain Entity
**File:** `src/Shared/Models/CoreEntities.cs`
```csharp
public class YourEntity : TenantEntity
{
    public string Name { get; set; }
    public DateTime CreatedAt { get; set; }
}
```

### 2. Create Repository
**File:** `src/Modules/YourModule/Repositories/YourRepository.cs`
```csharp
public class YourRepository : TenantRepository<YourEntity>
{
    public YourRepository(TabmsDbContext context) : base(context) { }
    
    public async Task<YourEntity> GetByNameAsync(string name)
        => await GetQueryable().FirstOrDefaultAsync(x => x.Name == name);
}
```

### 3. Create Service
**File:** `src/Modules/YourModule/Services/IYourService.cs`
```csharp
public interface IYourService
{
    Task<YourDto> GetAsync(Guid id);
    Task<YourDto> CreateAsync(CreateYourRequest request);
}
```

**File:** `src/Modules/YourModule/Services/YourService.cs`
```csharp
public class YourService : IYourService
{
    private readonly IRepository<YourEntity> _repository;
    private readonly IMapper _mapper;
    
    public YourService(IRepository<YourEntity> repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }
    
    public async Task<YourDto> GetAsync(Guid id)
    {
        var entity = await _repository.GetByIdAsync(id);
        return _mapper.Map<YourDto>(entity);
    }
}
```

### 4. Create DTOs
**File:** `src/Shared/DTOs/DtoModels.cs`
```csharp
public class CreateYourRequest
{
    public string Name { get; set; }
}

public class YourDto : BaseDto
{
    public string Name { get; set; }
}
```

### 5. Create Validators
**File:** `src/Shared/Validators/RequestValidators.cs`
```csharp
public class CreateYourRequestValidator : AbstractValidator<CreateYourRequest>
{
    public CreateYourRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);
    }
}
```

### 6. Create Controller
**File:** `src/Controllers/YourController.cs`
```csharp
[ApiController]
[Route("api/your")]
[Authorize]
public class YourController : ControllerBase
{
    private readonly IYourService _service;
    
    public YourController(IYourService service) => _service = service;
    
    [HttpGet("{id}")]
    public async Task<IActionResult> Get(Guid id)
    {
        var result = await _service.GetAsync(id);
        return Ok(result);
    }
}
```

### 7. Register in Program.cs
```csharp
builder.Services.AddScoped<IYourService, YourService>();
builder.Services.AddScoped<YourRepository>();
```

### 8. Update AutoMapper
**File:** `src/Shared/AutoMapper/MappingProfile.cs`
```csharp
CreateMap<YourEntity, YourDto>();
CreateMap<CreateYourRequest, YourEntity>();
```

---

## 🗄️ Database Migrations

```bash
# Create new migration
dotnet ef migrations add YourMigrationName

# Apply migrations to database
dotnet ef database update

# Revert to previous migration
dotnet ef database update PreviousMigrationName

# Remove last unapplied migration
dotnet ef migrations remove

# View SQL that will be executed
dotnet ef migrations script
```

---

## 🧪 Testing Endpoints

### Using Swagger UI
1. Go to `http://localhost:7001/swagger`
2. Click **Authorize** → Paste JWT token
3. Click endpoint → Click **Try it out** → Enter params → **Execute**

### Using curl
```bash
# GET request
curl http://localhost:7001/api/tenders/123 \
  -H "Authorization: Bearer <token>"

# POST request
curl -X POST http://localhost:7001/api/tenders \
  -H "Authorization: Bearer <token>" \
  -H "Content-Type: application/json" \
  -d '{"projectName":"New Project","budget":100000}'

# PUT request
curl -X PUT http://localhost:7001/api/tenders/123 \
  -H "Authorization: Bearer <token>" \
  -H "Content-Type: application/json" \
  -d '{"projectName":"Updated"}'

# DELETE request
curl -X DELETE http://localhost:7001/api/tenders/123 \
  -H "Authorization: Bearer <token>"
```

### Using Postman
1. Import from Swagger: `http://localhost:7001/swagger/v1/swagger.json`
2. Create Authorization header with JWT token
3. Call endpoints

---

## 🔐 JWT Token Generation

```csharp
// In AuthenticationService
var claims = new List<Claim>
{
    new Claim("sub", user.Id.ToString()),
    new Claim(ClaimTypes.Email, user.Email),
    new Claim("TenantId", user.TenantId), // CRITICAL for multi-tenancy!
    new Claim(ClaimTypes.Role, "Admin")
};

var identity = new ClaimsIdentity(claims);
var token = _tokenHandler.WriteToken(
    new JwtSecurityToken(
        issuer: _jwtSettings.Issuer,
        audience: _jwtSettings.Audience,
        claims: claims,
        expires: DateTime.UtcNow.AddMinutes(_jwtSettings.ExpirationMinutes),
        signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
    )
);
```

---

## 🤖 Using AI Orchestrator

### ✅ CORRECT - Always Use AIOrchestrator
```csharp
var response = await _aiOrchestrator.ExecuteAsync(new AIRequest
{
    UseCase = "DocumentAnalysis",
    Prompt = "Analyze this tender document...",
    Model = "gpt-4",
    MaxTokens = 2000
});

if (response.IsSuccess)
{
    var analysis = response.Content;
    _logger.LogInformation("Tokens used: {TokensUsed}, Cost: ${Cost}", 
        response.TokensUsed, response.CalculatedCost);
}
```

### ❌ WRONG - Never Do This
```csharp
// DON'T - Direct OpenAI calls scatter security/cost control
var response = await _openAiClient.CreateChatCompletionsAsync(...);
```

---

## 📨 Publishing Domain Events

### From Service
```csharp
var @event = new DocumentParsedEvent
{
    DocumentId = documentId,
    TenderId = tenderId,
    DocumentName = "contract.pdf",
    ExtractedText = "...",
    TenantId = currentTenantId
};

await _eventPublisher.PublishAsync(@event);
// All subscribed handlers execute in parallel
```

### Subscribing to Event
```csharp
public class DocumentParsedEventHandler : IDomainEventHandler<DocumentParsedEvent>
{
    public async Task HandleAsync(DocumentParsedEvent @event)
    {
        // Triggered automatically when DocumentParsedEvent published
        await _tenderAnalysisService.AnalyzeAsync(@event.DocumentId);
    }
}

// Auto-registered via AddDomainEventHandlers()
```

---

## 💾 Repository Operations

### CRUD Operations
```csharp
// Create
var entity = new Tender { ProjectName = "..." };
await _repository.AddAsync(entity);
await _repository.SaveAsync();

// Read
var tender = await _repository.GetByIdAsync(id);
var all = await _repository.GetAllAsync();
var filtered = await _repository.FindAsync(t => t.Status == "Active");

// Update
tender.ProjectName = "Updated";
await _repository.UpdateAsync(tender);
await _repository.SaveAsync();

// Delete (soft)
await _repository.RemoveAsync(tender);
await _repository.SaveAsync();
// Sets IsDeleted = true, DeletedAt = DateTime.UtcNow
```

### Pagination
```csharp
var query = _repository.GetQueryable().Where(t => t.Industry == "IT");
var (total, items) = await _repository.PaginateAsync(query, pageNumber: 1, pageSize: 10);
// Returns: (total count, items for page)
```

### Soft Delete Transparency
```csharp
// GetAllAsync automatically excludes deleted records
var items = await _repository.GetAllAsync();
// WHERE IsDeleted = 0 (applied automatically)

// Even specific queries filtered
var active = await _repository.FindAsync(t => t.Status == "Active");
// WHERE Status = 'Active' AND IsDeleted = 0
```

---

## 🧩 Multi-Tenancy

### Enforced at 3 Layers

**1. JWT Token** (Authentication)
```csharp
var tenantId = User.FindFirst("TenantId").Value;
// Extracted automatically in DbContext
```

**2. DbContext Filter** (EF Core)
```csharp
// In DbContext.OnModelCreating()
modelBuilder.Entity<Tender>()
    .HasQueryFilter(t => t.TenantId == _currentTenantId);
// Automatic on all queries
```

**3. SQL RLS** (Secondary defense)
```sql
-- Optional additional security at database level
SELECT * FROM Tenders
-- WHERE TenantId = @current_tenant_id (enforced by SQL policy)
```

### Creating Tenant-Aware Entities
```csharp
public class Tender : TenantEntity // Inherits TenantId property
{
    public string ProjectName { get; set; }
}

// TenantEntity sets TenantId automatically from JWT claim
// All queries auto-filtered
```

---

## 🔍 Logging & Debugging

### Structured Logging
```csharp
_logger.LogInformation("Processing {TenderId} for {TenantId}", tenderId, tenantId);
// Output: { "Timestamp": "...", "TenderId": "guid", "TenantId": "guid", "Message": "..." }

_logger.LogError(ex, "Error processing tender {TenderId}", tenderId);
// Exception logged with full stack trace
```

### View Logs
```bash
# Logs written to: logs/tabms-YYYYMMDD.txt
tail -f logs/tabms-20240115.txt

# Or in Application:
# Sync to Application Insights dashboard
```

### Debugging with VS Code
```bash
# 1. Set breakpoint
# 2. Run with debug
dotnet run --launch-profile https

# 3. Attach debugger or use VS Code Debug view
# 4. Step through code
```

---

## 🚀 Deployment Commands

### Docker
```bash
# Build image
docker build -t tabms.api:latest -f Dockerfile .

# Run container
docker run -p 5000:8080 \
  -e "ConnectionStrings__DefaultConnection=..." \
  -e "Jwt__SecretKey=..." \
  tabms.api:latest

# View logs
docker logs -f <container-id>

# Compose (dev)
docker-compose up --build
docker-compose down
```

### Azure CLI
```bash
# Build in ACR
az acr build --registry <registry> --image tabms.api:latest .

# Deploy to Container Apps
az containerapp update --name tabms-api --resource-group rg-tabms

# View logs
az containerapp logs show --name tabms-api -g rg-tabms --tail 20
```

---

## 🔧 Configuration

### Development (appsettings.Development.json)
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=TABMS_Dev;..."
  },
  "Logging": {
    "LogLevel": { "Default": "Debug" }
  },
  "FeatureManagement": {
    "AIOrchestration": true,
    "SimilarityEngine": false
  }
}
```

### Secrets (dotnet user-secrets)
```bash
dotnet user-secrets init
dotnet user-secrets set "Jwt:SecretKey" "your-secret"
dotnet user-secrets set "OpenAI:ApiKey" "your-key"
dotnet user-secrets list
```

### Production (Azure Key Vault)
```csharp
// Automatically loaded in Azure Container Apps
// No secrets in appsettings.json
```

---

## ⚡ Performance Optimization

### Query Optimization
```csharp
// ❌ BAD - N+1 queries
var tenders = await _repository.GetAllAsync(); // 1 query
foreach (var tender in tenders)
{
    var documents = await _docRepo.FindAsync(d => d.TenderId == tender.Id); // N queries
}

// ✅ GOOD - Single efficient query
var query = dbContext.Tenders
    .Include(t => t.Documents)
    .AsNoTracking(); // Don't track for read-only
var tenders = await _repository.PaginateAsync(query, page, size);
```

### Caching Strategy
```csharp
var KEY = $"tender:{tenderId}";
var cached = await _cache.GetAsync<TenderDto>(KEY);
if (cached == null)
{
    cached = await _tenderService.GetAsync(tenderId);
    await _cache.SetAsync(KEY, cached, TimeSpan.FromMinutes(5));
}
```

### Database Indexes
```csharp
// In DbContext.OnModelCreating():
modelBuilder.Entity<Tender>()
    .HasIndex(t => new { t.TenantId, t.Status })
    .IsUnique(false);
```

---

## 📊 Monitoring

### Health Check
```bash
curl http://localhost:7001/health
# Response: { "status": "healthy", "timestamp": "..." }
```

### Hangfire Dashboard
```
http://localhost:7001/hangfire
# View background jobs, recurring jobs, queues
```

### SignalR Debugging
```javascript
// Client-side
const connection = new signalR.HubConnectionBuilder()
    .withUrl("/hubs/job-status")
    .withAutomaticReconnect()
    .build();

connection.on("Progress", (data) => console.log("Progress:", data));
connection.start();
```

---

## 🐛 Common Errors & Fixes

| Error | Cause | Fix |
|-------|-------|-----|
| `TenantId claim not found` | No TenantId in JWT | Add to LoginResponse token claims |
| `SqlException: Invalid column` | Migration not applied | `dotnet ef database update` |
| `402: Payment Required (OpenAI)` | API quota exceeded | Check OpenAI usage in Azure portal |
| `DbUpdateConcurrencyException` | optimistic locking conflict | Reload entity before update |
| `RedisConnectionException` | Redis not running | `docker run -d -p 6379:6379 redis` |

---

## 📚 Key Files Reference

| File | Purpose |
|------|---------|
| `Program.cs` | DI, middleware, configuration |
| `TabmsDbContext.cs` | EF Core configuration, RLS |
| `Repository.cs` | CRUD operations, soft delete |
| `AIOrchestrationService.cs` | Central AI hub |
| `DomainEventPublisher.cs` | Event pub-sub |
| `ApplicationExceptions.cs` | Exception handling |
| `TendersController.cs` | REST endpoints (copy pattern) |
| `DtoModels.cs` | Request/response DTOs |
| `RequestValidators.cs` | Input validation |
| `MappingProfile.cs` | AutoMapper configurations |

---

## ✨ Best Practices Checklist

- ✅ All services use `IRepository<T>` not direct DbContext
- ✅ All AI calls go through `IAIOrchestrator`
- ✅ All requests validated with `IValidator<T>`
- ✅ All exceptions inherit from `ApplicationException`
- ✅ All DTOs map from entities via AutoMapper
- ✅ All tenants isolated by query filter + JWT claim
- ✅ All background jobs go through Hangfire
- ✅ All real-time updates via SignalR
- ✅ All sensitive data logged with care (no passwords/PII)
- ✅ All changes soft-deleted not hard-deleted (IsDeleted flag)

---

**For detailed guides, see:** README.md, IMPLEMENTATION-STATUS.md, ARCHITECTURE.md
