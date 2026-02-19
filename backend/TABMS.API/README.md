# TABMS Backend - Implementation Guide

## Overview

This is the backend API for **TABMS (Tender Analysis & Bid Management System)** - a modular monolith built with **.NET 8** using a domain-driven design (DDD) approach.

**Current Status:** Phase 1 - MVP Foundation (Sprint 1-2 complete)

---

## Architecture

### Technology Stack

- **Framework:** ASP.NET Core 8
- **Database:** Azure SQL Server (multi-tenant with row-level security)
- **Caching:** Redis (Hangfire jobs, session caching)
- **Background Jobs:** Hangfire (local in-process, cloud via Azure Service Bus)
- **Real-time:** SignalR (job status push updates)
- **AI/ML:** OpenAI GPT-4 via Azure.AI.OpenAI SDK
- **ORM:** Entity Framework Core 8
- **Validation:** FluentValidation
- **Mapping:** AutoMapper
- **Logging:** Serilog → Structured logs to file + Application Insights
- **OpenAPI:** Swagger/OpenAPI v3.0

### Architecture Pattern: Modular Monolith

```
┌─────────────────────────────────────────────────────┐
│                    API Gateway                       │
├─────────────────────────────────────────────────────┤
│                 API Controllers (REST)               │
├─────────────────────────────────────────────────────┤
│              Domain Services Layer (13 modules)      │
│  ┌──────────────────────────────────────────────┐   │
│  │ DocumentIntelligence  TenderAnalysis         │   │
│  │ ComplianceEngine      RiskEngine             │   │
│  │ CostEstimation        DecisionEngine         │   │
│  │ SimilarityEngine      NotificationService    │   │
│  │ ScheduleManagement    ... (more)             │   │
│  └──────────────────────────────────────────────┘   │
├─────────────────────────────────────────────────────┤
│         Core Infrastructure Services                │
│  ┌──────────────────────────────────────────────┐   │
│  │ AIOrchestrator (Central AI Hub)              │   │
│  │ - Prompt versioning & token tracking         │   │
│  │ - Security (injection detection, PII masking)│   │
│  │ - Cost calculation & observability           │   │
│  │                                              │   │
│  │ DomainEventPublisher (async pub/sub)         │   │
│  │ - In-memory event bus (Phase 1)              │   │
│  │ - Service Bus ready (Phase 2)                │   │
│  │                                              │   │
│  │ RuleEngine (DB-driven compliance rules)      │   │
│  │ ExceptionHandlingMiddleware                  │   │
│  └──────────────────────────────────────────────┘   │
├─────────────────────────────────────────────────────┤
│          Data Access Layer (Repository Pattern)     │
│  ┌──────────────────────────────────────────────┐   │
│  │ IRepository<T> - Generic CRUD interface      │   │
│  │ Repository<T> - Base implementation          │   │
│  │ TenantRepository<T> - Multi-tenant isolation │   │
│  └──────────────────────────────────────────────┘   │
├─────────────────────────────────────────────────────┤
│              Entity Framework Core                   │
│              (15 core + 11 supporting entities)      │
├─────────────────────────────────────────────────────┤
│        Azure SQL Server + Redis/Hangfire             │
└─────────────────────────────────────────────────────┘
```

### Multi-Tenancy Strategy

**Defense in Depth:**
1. **JWT Token:** TenantId claim extracted from token
2. **DbContext Filter:** Automatic row-level security via `HasQueryFilter()`
3. **SQL RLS:** Secondary security layer in database (policies evaluated at query execution)
4. **Index Optimization:** All queries indexed by (TenantId, other fields)

**Enforcement:** Every query automatically filtered by current tenant:
```csharp
// In DbContext:
modelBuilder.Entity<Tender>()
    .HasQueryFilter(t => t.TenantId == _currentTenantId);
    
// Result: All queries automatically include WHERE clause
```

---

## Project Structure

```
TABMS.API/
├── src/
│   ├── Program.cs                          # Entry point, DI registration, middleware
│   ├── appsettings.json                    # Configuration (dev defaults)
│   ├── appsettings.Development.json        # Development overrides
│   │
│   ├── Controllers/                        # REST API endpoints
│   │   ├── TendersController.cs            # CRUD operations on tenders
│   │   ├── DocumentsController.cs          # Document upload/retrieval
│   │   ├── ComplianceController.cs         # Compliance assessment endpoints
│   │   └── ... (one controller per module)
│   │
│   ├── Modules/                            # Domain module implementations (13 modules)
│   │   ├── DocumentIntelligence/
│   │   │   ├── Services/
│   │   │   │   └── DocumentParsingService.cs
│   │   │   ├── Repositories/
│   │   │   │   └── DocumentRepository.cs
│   │   │   └── EventHandlers/
│   │   │       └── DocumentParsedEventHandler.cs
│   │   ├── TenderAnalysis/
│   │   ├── ComplianceEngine/
│   │   ├── RiskEngine/
│   │   ├── CostEstimation/
│   │   ├── DecisionEngine/
│   │   └── ... (7 more modules)
│   │
│   ├── Shared/                             # Cross-cutting concerns
│   │   ├── Models/
│   │   │   ├── BasEntity.cs                # Base entity with soft delete
│   │   │   ├── CoreEntities.cs             # 15 core domain entities
│   │   │   └── AuthAndAIEntities.cs        # Authentication + AI/ML entities
│   │   ├── DTOs/
│   │   │   └── DtoModels.cs                # All request/response DTOs
│   │   ├── Validators/
│   │   │   └── RequestValidators.cs        # FluentValidation rules
│   │   ├── Exceptions/
│   │   │   └── ApplicationExceptions.cs    # Custom exceptions + middleware
│   │   ├── Extensions/
│   │   │   └── ExceptionHandlingExtensions.cs
│   │   └── AutoMapper/
│   │       └── MappingProfile.cs           # Entity ↔ DTO mappings
│   │
│   ├── AI/                                 # AI/ML infrastructure
│   │   ├── AIOrchestration/
│   │   │   └── AIOrchestrationService.cs   # Central AI hub (NO direct OpenAI calls from modules!)
│   │   ├── RuleEngine/
│   │   │   └── RuleEngineService.cs        # Rule evaluation
│   │   ├── SimilarityEngine/
│   │   │   └── SimilarityEngineService.cs  # Tender similarity matching
│   │   └── Observability/
│   │       └── DecisionLogging.cs          # Decision audit trail
│   │
│   ├── DomainEvents/                       # Event pub-sub infrastructure
│   │   ├── IDomainEvent.cs                 # Event interfaces + contracts
│   │   ├── DomainEventPublisher.cs         # In-memory event bus
│   │   └── DomainEventExtensions.cs        # DI registration
│   │
│   ├── Infrastructure/                     # Infrastructure concerns
│   │   ├── Persistence/
│   │   │   ├── TabmsDbContext.cs           # EF Core DbContext
│   │   │   ├── Repositories/
│   │   │   │   └── Repository.cs           # Generic repository pattern
│   │   │   └── Migrations/                 # EF Core migrations (auto-generated)
│   │   ├── Caching/
│   │   │   └── CacheService.cs             # Redis wrapper
│   │   └── Storage/
│   │       └── BlobStorageService.cs       # Azure Blob Storage integration
│   │
│   └── TABMS.API.csproj                  # Project file with NuGet dependencies
│
├── tests/                                  # Unit & integration tests (Phase 2)
│   ├── TABMS.API.Tests/
│   ├── TABMS.API.IntegrationTests/
│   └── TABMS.API.E2ETests/
│
└── TABMS.API.sln                          # Solution file
```

---

## Core Entities (Domain Model)

### Tender (Aggregate Root)
Main tender document being analyzed for bid/no-bid decision.
```
Tender
├── Documents (1:N)
├── TenderAnalysis (1:N)
├── ComplianceAssessments (1:N)
├── CostSheets (1:N)
├── RiskAssessments (1:N)
└── BidDecisions (1:N)
```

### Document Processing Pipeline
```
Document (uploaded) 
→ [DocumentParsingService] 
→ Clauses extracted (1:N) 
→ DocumentParsedEvent 
→ [TenderAnalysisService] 
→ TenderAnalysis
```

### Compliance Evaluation
```
ComplianceAssessment
└── Deviations (1:N) - Individual rule violations
    ├── RuleId (reference to RuleDefinition)
    ├── Severity (High/Medium/Low)
    ├── CostImpact
    └── Suggested mitigation
```

### Risk Scoring
```
RiskAssessment
├── RiskFactors (1:N)
│   ├── Likelihood (0-1)
│   ├── Impact (0-1)
│   ├── RiskScore = Likelihood × Impact
│   └── MitigationActions (1:N)
└── OverallRiskScore (0-100)
```

### Bid Decision
```
BidDecision
├── Recommendation ("Bid", "No Bid", "Hold")
├── OverallScore (0-100)
├── WinProbability (0-1)
└── ScoringFactors (1:N)
    ├── Compliance fit score
    ├── Risk assessment score
    ├── Cost competitiveness score
    └── Historical similarity score
```

---

## Service Layer Pattern

Each module follows this template:

### 1. Service Interface
```csharp
public interface IDocumentParsingService
{
    Task<ParsedDocumentResult> ParseDocumentAsync(Guid documentId);
    Task<List<ClauseExtractionResult>> ExtractClausesAsync(string text);
}
```

### 2. Service Implementation
```csharp
public class DocumentParsingService : IDocumentParsingService
{
    // Dependencies injected
    private readonly IRepository<Document> _documentRepository;
    private readonly IDomainEventPublisher _eventPublisher;
    private readonly IAIOrchestrator _aiOrchestrator; // NO direct OpenAI!
    
    public async Task<ParsedDocumentResult> ParseDocumentAsync(Guid documentId)
    {
        // 1. Get document
        // 2. Read from blob
        // 3. Extract text
        // 4. Save clauses
        // 5. Publish DocumentParsedEvent
    }
}
```

### 3. Repository (Data Access)
```csharp
public class DocumentRepository : TenantRepository<Document>
{
    // Inherits CRUD from TenantRepository<T>
    // Adds document-specific queries
    
    public async Task<List<Document>> GetByTenderIdAsync(Guid tenderId)
    {
        return await GetQueryable()
            .Where(d => d.TenderId == tenderId)
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync();
    }
}
```

### 4. Domain Event Handler (Async Communication)
```csharp
public class DocumentParsedEventHandler : IDomainEventHandler<DocumentParsedEvent>
{
    public async Task HandleAsync(DocumentParsedEvent @event)
    {
        // React to document parsed event
        // Example: Trigger TenderAnalysis
        var analysis = await _tenderAnalysisService.AnalyzeDocumentAsync(@event.DocumentId);
    }
}
```

### 5. Controller (REST Endpoint)
```csharp
[ApiController]
[Route("api/documents")]
[Authorize]
public class DocumentsController : ControllerBase
{
    [HttpPost("{tenderId}/upload")]
    public async Task<IActionResult> UploadDocument(Guid tenderId, IFormFile file)
    {
        // Validate
        // Save to blob
        // Create Document entity
        // Trigger DocumentParsingService
    }
}
```

---

## AI/ML Infrastructure

### Critical Requirement: No Direct OpenAI Calls from Modules

**Problem:** Scattered AI calls make token tracking, cost control, and security difficult.

**Solution:** Central **AIOrchestrator** hub:

```csharp
// ❌ WRONG - Don't do this from modules:
var response = await _openAiClient.CreateChatCompletionsAsync(...);

// ✅ CORRECT - Always use AIOrchestrator:
var response = await _aiOrchestrator.ExecuteAsync(
    new AIRequest 
    { 
        UseCase = "DocumentAnalysis",
        Prompt = "Analyze this tender...",
        Model = "gpt-4"
    }
);
```

### AIOrchestrator 9-Step Execution Flow

```
1. Input Validation      (UseCase, Prompt non-empty, Temperature valid)
2. Security Check        (Detect SQL injection, prompt injection)
3. Feature Flag Check    (Is "AIOrchestration" enabled?)
4. Prompt Versioning    (Get latest approved prompt from DB)
5. OpenAI API Call      (Execute with token/cost tracking)
6. PII Detection        (Find emails, SSNs, credit cards)
7. PII Masking          (Replace with [EMAIL_MASKED], etc.)
8. Response Building    (Confidence score, token count, cost)
9. Decision Logging     (Audit trail: prompt + response + cost + user)
```

### Prompt Versioning System

```csharp
// PromptVersion entity
{
    Id: guid
    TemplateId: guid (reference to PromptTemplate)
    VersionNumber: 1, 2, 3...
    PromptText: "Analyze this tender for..."
    IsActive: true
    SuccessRate: 0.87
    TimesUsed: 234
    DeployedAt: 2024-01-15
}

// Allows A/B testing and rollback
var response = await _aiOrchestrator.ExecuteAsync(request);
// Uses PromptTemplate where IsActive=true automatically
```

---

## Configuration

### appsettings.json

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=TABMS_Dev;...",
    "Redis": "localhost:6379"
  },
  "Jwt": {
    "SecretKey": "your-secret-key",
    "Issuer": "TABMS.API",
    "Audience": "TABMS.Client"
  },
  "OpenAI": {
    "Endpoint": "https://<resource>.openai.azure.com/",
    "ApiKey": "your-key"
  },
  "FeatureManagement": {
    "AIOrchestration": true,
    "RuleEngine": true,
    "SimilarityEngine": false
  }
}
```

---

## Database Schema

### Multi-Tenant Setup
```sql
-- Row-Level Security policy
CREATE SECURITY POLICY rls_tenant_filter
    ADD FILTER PREDICATE dbo.fn_TenantFilter(TenantId)
        ON [dbo].[Tenders]
    WITH (STATE = ON);
```

### Soft Delete Support
```csharp
// All entities have IsDeleted flag
public abstract class BaseEntity
{
    public Guid Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
    public bool IsDeleted { get; set; }
}

// Repository automatically filters out deleted records
var tenders = await _tenderRepository.GetAllAsync();
// WHERE IsDeleted = 0 (applied automatically)
```

---

## Development Setup

### Prerequisites
- **.NET 8 SDK** ([download](https://dotnet.microsoft.com/download/dotnet/8.0))
- **SQL Server** (Express or LocalDB)
- **Redis** (optional for dev, required for Hangfire)
- **Visual Studio 2022** or **VS Code**

### 1. Clone Repository
```bash
git clone <repository-url>
cd TABMS
```

### 2. Configure Database
```bash
# Update connection string in appsettings.Development.json
"DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=TABMS_Dev;..."
```

### 3. Create Database & Migrations
```bash
cd backend/TABMS.API/src
dotnet ef migrations add Initial
dotnet ef database update
```

### 4. Configure Secrets (Local Development)
```bash
dotnet user-secrets init
dotnet user-secrets set "Jwt:SecretKey" "your-dev-secret"
dotnet user-secrets set "OpenAI:ApiKey" "your-key"
```

### 5. Run API
```bash
dotnet run

# API running at https://localhost:7001
# Swagger UI at https://localhost:7001/swagger
# Hangfire Dashboard at https://localhost:7001/hangfire
```

---

## Testing

### Unit Testing Template
```csharp
[TestFixture]
public class DocumentParsingServiceTests
{
    [Test]
    public async Task ParseDocument_WithValidPdf_ReturnsExtractedText()
    {
        // Arrange
        var service = new DocumentParsingService(...);
        
        // Act
        var result = await service.ParseDocumentAsync(documentId);
        
        // Assert
        Assert.That(result.ExtractedText, Is.Not.Empty);
        Assert.That(result.ClauseCount, Is.GreaterThan(0));
    }
}
```

---

## Deployment

### Docker (Development)
```bash
docker-compose up --build

# API available at http://localhost:5000
# Frontend available at http://localhost:3000
```

### Azure Container Apps (Production)
```bash
# Build container
docker build -t tabms.api:latest -f Dockerfile .

# Push to Azure Container Registry
az acr build --registry <registry-name> --image tabms.api:latest .

# Deploy to Container Apps
az containerapp update --name tabms-api --resource-group rg-tabms ...
```

---

## Common Tasks

### Add a New Domain Module

1. Create folder: `src/Modules/YourModuleName/`
2. Create service interface: `Services/IYourService.cs`
3. Create service implementation: `Services/YourService.cs`
4. Create repository: `Repositories/YourRepository.cs`
5. Create event handler: `EventHandlers/YourEventHandler.cs`
6. Create controller: `Controllers/YourController.cs`
7. Register in Program.cs:
   ```csharp
   builder.Services.AddScoped<IYourService, YourService>();
   builder.Services.AddScoped<YourRepository>();
   ```

### Create Database Migration
```bash
dotnet ef migrations add YourMigrationName
dotnet ef database update
```

### Add Validator
```csharp
public class YourRequestValidator : AbstractValidator<YourRequest>
{
    public YourRequestValidator()
    {
        RuleFor(x => x.Property)
            .NotEmpty()
            .MaximumLength(100);
    }
}

// Auto-registered via FluentValidation


```

---

## Performance Optimization

### Caching Strategy
```csharp
// Redis cache expensive queries
var cached = await _cache.GetAsync("tender:" + tenderId);
if (cached == null)
{
    cached = await _repository.GetByIdAsync(tenderId);
    await _cache.SetAsync("tender:" + tenderId, cached, TimeSpan.FromMinutes(5));
}
```

### Database Indexing
```csharp
// High-query columns are indexed in DbContext
modelBuilder.Entity<Tender>()
    .HasIndex(t => new { t.TenantId, t.Status })
    .IsUnique(false);
```

### Batch Operations
```csharp
// Use AddRangeAsync for bulk inserts
await _clauseRepository.AddRangeAsync(clauses);
await _clauseRepository.SaveAsync(); // Single DB commit
```

---

## Monitoring & Logging

### Structured Logging (Serilog)
```csharp
_logger.LogInformation("Processing tender {TenderId} for tenant {TenantId}", 
    tenderId, tenantId);
// Output: {"Timestamp": "...", "TenderId": "...", "Message": "..."}
```

### Application Insights Integration
```csharp
builder.Services.AddApplicationInsightsTelemetry();

// Tracks:
// - Request/response times
// - Exception stack traces
// - Custom metrics (AI token usage, etc.)
```

### Health Checks
```csharp
// Health check endpoint
app.MapGet("/health", () => 
    Results.Ok(new { status = "healthy", timestamp = DateTime.UtcNow }));
```

---

## Security Checklist

- [ ] JWT token validation on all protected endpoints
- [ ] TenantId filtering at DbContext + SQL RLS layers
- [ ] Input validation via FluentValidation
- [ ] SQL injection prevention via parameterized queries (EF Core)
- [ ] XSS prevention via JSON serialization
- [ ] HTTPS enforcement in production
- [ ] Secrets in Azure Key Vault (not appsettings)
- [ ] Rate limiting on public endpoints
- [ ] Audit logging for sensitive operations
- [ ] Encryption for PII (emails, credentials)

---

## Next Steps (Phase 1 Sprint 3-5)

1. ✅ Core infrastructure (completed)
2. --> Create EF Core migrations and verify database schema
3. --> Implement 13 domain module services (parallel teams)
4. --> Create REST controllers for all modules
5. --> Implement authentication service (JWT generation)
6. --> Setup Hangfire background jobs
7. --> Implement SignalR real-time updates
8. --> Integration & smoke testing
9. --> Azure deployment (Bicep templates)

---

## Resources

- **EF Core Documentation:** https://docs.microsoft.com/en-us/ef/core/
- **.NET API Documentation:** https://docs.microsoft.com/en-us/dotnet/api/
- **ASP.NET Core Best Practices:** https://docs.microsoft.com/en-us/aspnet/core/
- **Serilog Documentation:** https://github.com/serilog/serilog/wiki
- **FluentValidation:** https://fluentvalidation.net/
- **AutoMapper:** https://automapper.org/
- **Hangfire:** https://www.hangfire.io/
- **SignalR:** https://docs.microsoft.com/en-us/aspnet/core/signalr/

---

## Support

For questions/issues:
- Check [MODULE-BOUNDARIES.md](../MODULE-BOUNDARIES.md) for module responsibilities
- Review [AI-ML-INFRASTRUCTURE.md](../AI-ML-INFRASTRUCTURE.md) for AI orchestrator details
- Consult [ARCHITECTURE.md](../ARCHITECTURE.md) for high-level architecture decisions

---

**Last Updated:** [Current Date]  
**Phase:** Phase 1 MVP (Sprint 1-2 complete)  
**Team Size:** 3-4 developers
