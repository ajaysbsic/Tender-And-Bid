# TABMS Architecture - Modular Monolith (Phase 1)

## Overview

TABMS is built as a **modular monolith** in Phase 1 with a clear migration path to microservices in Phase 2. This document explains the architectural decisions and rationale.

## Why Modular Monolith for Phase 1?

### The Real Problem with Microservices for MVP

Both previous plans assumed:
- ✗ Scale from day-1
- ✗ Large DevOps-mature team
- ✗ Production traffic requiring independent scaling
- ✗ Stable requirements

**Your actual reality:**
- ✓ New product MVP stage
- ✓ AI/ML workflow experimentation
- ✓ Country logic (LOTAM) still forming
- ✓ Domain boundaries evolving
- ✓ Small team (3-4 developers)
- ✓ Iteration speed is critical

**Result:** Microservices now = architectural debt + delivery friction + 6-9 month delay.

### Comparison Table

| Factor | Monolith | Microservices |
|--------|----------|---------------|
| **Iteration Speed** | Local testing (1 command) | Distributed debugging (15+ containers) |
| **AI Experimentation** | Change prompt, redeploy 1 unit | Change prompt, coordinate 13 services |
| **Feature Development** | Add rule engine feature → single PR | Coordinate services → 3-4 PRs |
| **Data Consistency** | Transactions within module → straightforward | Eventual consistency → orchestration nightmare |
| **Team Velocity** | 1 codebase + 1 release cycle | 13 codebases + 13 release cycles |
| **DevOps Overhead** | 1 container + 1 deployment | 13 containers + 13 deployments |
| **Debugging** | Stack trace → root cause | Logs scattered across 13 services |
| **Onboarding** | New dev: clone 1 repo, build locally | New dev: understand 13 services, 1hr setup |
| **Production Support** | One binary to monitor | Alert fatigue across 13 services |
| **Time to MVP (Phase 1)** | 3-4 months | 6-9 months |

### Key Insight

> **Your biggest risk is NOT scaling. Your biggest risk is rigidity + slow iteration + complexity in AI workflows.**
>
> You need **flexibility > scalability** for Phase 1.

## Modular Monolith Design

**Modular** means:
- Clear domain boundaries inside codebase (not RPC/HTTP)
- Each domain has own controllers/services/repositories (no shared state)
- Domains communicate via internal interfaces + domain events
- Can extract to microservices with minimal refactoring (no coupling)
- Enables team to own domains independently

**Monolithic** means:
- Single deployable binary
- Single process
- Shared database (with row-level security for multi-tenancy)
- Internal async messaging (no Service Bus yet)
- No service-to-service HTTP calls (avoids distributed complexity)

## Architecture Diagram

```
┌─────────────────────────────────────────────────────────────┐
│                    Angular 18 SPA (Dark)                     │
│            14 Lazy-Loaded Feature Modules                    │
└──────────────────────────┬──────────────────────────────────┘
                           │ HTTP + WebSocket (SignalR)
                           ↓
┌─────────────────────────────────────────────────────────────┐
│              TABMS.API (.NET 8 Monolith)                     │
│            Single Container, Single Process                  │
│                                                               │
│  ┌─────────────────────────────────────────────────────────┐ │
│  │ Presentation Layer (OpenAPI, Controllers, SignalR Hubs) │ │
│  └─────────────────────────────────────────────────────────┘ │
│                           ↓                                  │
│  ┌─────────────────────────────────────────────────────────┐ │
│  │ 13 Domain Modules (NOT Microservices, Internal only)    │ │
│  │                                                          │ │
│  │ DocumentIntelligence → TenderAnalysis → Compliance      │ │
│  │       ↓                      ↓              ↓            │ │
│  │ Risk ← Cost ← FeasibilityTracker ← Rules               │ │
│  │       ↓                      ↓              ↓            │ │
│  │ Decision ← Intelligence ← Similarity ← Timeline         │ │
│  │                                                          │ │
│  │ + Auth, Audit, StandardsLibrary, Dashboard              │ │
│  │                                                          │ │
│  │ Modules communicate:                                     │ │
│  │  - Direct: Services/DI (synchronous)                    │ │
│  │  - Async: Domain Events (pub-sub, internal only)        │ │
│  │                                                          │ │
│  └─────────────────────────────────────────────────────────┘ │
│                           ↓                                  │
│  ┌─────────────────────────────────────────────────────────┐ │
│  │ AI/ML Core Services (Shared across all modules)         │ │
│  │                                                          │ │
│  │ • AIOrchestrator (no direct OpenAI calls)               │ │
│  │ • RuleEngine (DB-driven, LOTAM-ready)                   │ │
│  │ • SimilarityEngine (TF-IDF + SQL vectors)                │ │
│  │ • BackgroundJobProcessor (Hangfire)                     │ │
│  │ • FeatureToggleService (safe rollout)                   │ │
│  │ • ObservabilityService (decision logs)                  │ │
│  │                                                          │ │
│  └─────────────────────────────────────────────────────────┘ │
│                           ↓                                  │
│  ┌─────────────────────────────────────────────────────────┐ │
│  │ Domain Events Bus (Async, internal, in-memory)          │ │
│  │                                                          │ │
│  │ DocumentParsed → TenderAnalysis                         │ │
│  │ DeviationsFound → RiskAssessment                        │ │
│  │ CostEstimated → DecisionEngine                          │ │
│  │ BidDecisionMade → Dashboard (real-time via SignalR)     │ │
│  │                                                          │ │
│  └─────────────────────────────────────────────────────────┘ │
│                           ↓                                  │
│  ┌─────────────────────────────────────────────────────────┐ │
│  │ Data Access (EF Core + Repositories)                    │ │
│  │ All queries through repositories (no scattered logic)   │ │
│  │                                                          │ │
│  └─────────────────────────────────────────────────────────┘ │
│                                                               │
│  ┌─────────────────────────────────────────────────────────┐ │
│  │ Infrastructure Services                                 │ │
│  │ • Caching (Redis)                                       │ │
│  │ • Job Scheduling (Hangfire)                             │ │
│  │ • Configuration (IOptions, Key Vault)                   │ │
│  │ • Logging (Serilog)                                     │ │
│  │                                                          │ │
│  └─────────────────────────────────────────────────────────┘ │
│                                                               │
└─────────────────────────────────────────────────────────────┘
                           ↓
        ┌──────────────────┬──────────────────┐
        ↓                  ↓                   ↓
   [Azure SQL]         [Redis Cache]    [Hangfire Jobs]
   (Multi-Tenant)      (Session, RLS)   (Background Tasks)
   (Row-Level Security)
```

## Layer Structure

### 1. Presentation Layer
- **Controllers:** DocumentController, TenderController, RiskController, etc.
- **SignalR Hubs:** JobStatusHub (real-time job updates)
- **Middleware:** Authentication, Authorization, Error Handling
- **DTOs:** Clean contract between API and frontend

### 2. Domain Modules (13 Total)

Each module has:
```
DocumentIntelligence/
├── Services/
│   ├── IDocumentParser.cs
│   ├── DocumentParsingService.cs
│   └── OCRStrategyFactory.cs
├── Factories/
│   └── OCRStrategyFactory.cs (Strategy pattern for different OCR providers)
├── Models/
│   ├── Document.cs
│   ├── Clause.cs
│   └── DocumentMetadata.cs
├── Repositories/
│   ├── IDocumentRepository.cs
│   └── DocumentRepository.cs
├── Events/
│   └── DocumentParsedEvent.cs
└── Validators/
    └── DocumentValidator.cs
```

**Modules communicate via:**
- **Direct**: Injected services (synchronous, same-process)
- **Async**: Domain events (pub-sub, within monolith)

**NO inter-service HTTP calls** (eliminates distributed complexity for Phase 1).

### 3. AI/ML Core Services

**AIOrchestrator** (Central Hub)
- All AI requests funnel through single interface
- Never call OpenAI directly from modules
- Handles: token tracking, prompt versioning, security, routing
- Logs every AI decision with confidence score

**RuleEngine**
- Database-driven business logic (no hardcoding)
- Rules versioned and audited
- LOTAM-ready (country-specific rules in DB)

**SimilarityEngine**
- Day-1: TF-IDF (keyword overlap, clause matching)
- Phase 2: SQL Server vector embeddings + semantic search
- Caching: Redis for frequently compared tenders

**BackgroundJobProcessor**
- Hangfire for local/dev (in-process)
- Service Bus for production (cloud native)
- No coupling between modules and job system

**FeatureToggleService**
- Gradual rollout of new features
- Platform for A/B testing
- Safe experiment with LOTAM, negotiation AI, etc.

**ObservabilityService**
- Decision logs with confidence scores
- AI audit trail (prompt, response, feedback)
- Metrics: tokens used, latency, success rate

### 4. Domain Events Bus

**Non-distributed, in-memory pub-sub:**
- DocumentParsed → Triggers TenderAnalysis
- DeviationsFound → Triggers RiskAssessment
- CostEstimatedà → Triggers DecisionEngine
- BidDecisionMade → Updates Dashboard (SignalR)

**Run in same process:**
- No external broker yet (eliminates eventual consistency pain)
- Handlers fire synchronously or queued via Hangfire
- Extracted to Service Bus in Phase 2 when needed

### 5. Data Access Layer

**Entity Framework Core:**
- All queries through repositories (no scattered data access)
- DbContext per module (logical grouping)
- Migrations versioned in Git

**Single Database (Azure SQL):**
- Row-level security (RLS) for multi-tenancy
- All module tables in one schema
- Extract data stores in Phase 2 only when specific module scales

## Design Patterns

### Factory Pattern
```csharp
// OCRStrategyFactory - for different OCR providers
public interface IOCRStrategy
{
    Task<string> ExtractTextAsync(byte[] documentBytes);
}

public class OCRStrategyFactory
{
    public IOCRStrategy Create(string provider) => provider switch
    {
        "AzureFormRecognizer" => new AzureFormRecognizerOCR(),
        "TextractOCR" => new AWSTextractOCR(), // Phase 2: AWS option
        _ => new SimpleOCR()
    };
}
```

**LOTAM-ready:** Swap OCR provider per country via config.

### Strategy Pattern
```csharp
// Risk scoring varies by industry
public interface IRiskScoringStrategy
{
    Task<RiskScoringResult> ScoreAsync(Guid tenderId, Dictionary<string, object> tenderData);
}

// Implementations: HighTechRiskStrategy, ManufacturingRiskStrategy, etc.
```

### Repository Pattern
```csharp
public interface ITenderRepository
{
    Task<Tender?> GetByIdAsync(Guid tenderId);
    Task<List<Tender>> GetByComplianceStatusAsync(string status);
    Task AddAsync(Tender tender);
    Task SaveAsync();
}
```

### Mediator Pattern (Commands/Queries)
```csharp
// Request
public class AnalyzeTenderCommand : IRequest<TenderAnalysisResult>
{
    public Guid TenderId { get; set; }
    public string DocumentPath { get; set; }
}

// Handler
public class AnalyzeTenderCommandHandler : IRequestHandler<AnalyzeTenderCommand, TenderAnalysisResult>
{
    public async Task<TenderAnalysisResult> Handle(AnalyzeTenderCommand request, CancellationToken ct)
    {
        // Orchestrate modules via handlers
    }
}
```

## Multi-Tenancy

**Row-Level Security (RLS) in SQL Server:**
```sql
-- Every table has TenantId column
CREATE TABLE Tender (
    TenderId UNIQUEIDENTIFIER PRIMARY KEY,
    TenantId NVARCHAR(MAX) NOT NULL,
    ... other columns ...
)

-- RLS policy: user sees only their tenant's data
CREATE SECURITY POLICY FilterTendersByTenant
ADD FILTER PREDICATE dbo.TenantFilter(TenantId)
ON dbo.Tender
WITH (STATE = ON)
```

**In Entity Framework:**
```csharp
// Global filter added to all queries
modelBuilder.Entity<Tender>().HasQueryFilter(t => t.TenantId == _currentTenantId);
```

**JWT Claim:** Tenant ID extracted from JWT token.

## Security Layers

1. **API Layer:** JWT + RBAC (AuthModule)
2. **Database Layer:** RLS (SQL Server)
3. **AI Layer:** Prompt injection guards, PII detection (AIOrchestrator)
4. **Audit Trail:** Every decision logged with user context

## Deployment Architecture

### Phase 1: Single Container on Azure Container Apps
```
Azure Container Apps
└── TABMS.API (single container, auto-scaled based on CPU/memory)
    ├── .NET 8 monolith
    ├── Hangfire job processor
    └── SignalR for real-time updates

↓ (Dependencies)

Azure SQL Database (multi-tenant)
Azure Redis Cache
Azure Service Bus (for Hangfire in production)
Azure Blob Storage (document uploads)
Azure Key Vault (secrets)
Azure Application Insights (monitoring)
```

### Phase 2: With Microservices Extraction
```
Extracted Services (only when specific triggers hit):
├── DocumentIntelligenceService (if doc parsing CPU >80%)
├── AIOrchestrationService (if AI queue >1000)
├── IntelligenceService (if analytics queries slow)
└── LOTAMIntelligenceService (if LOTAM data scales 10x)

Still in Monolith:
├── All other modules
└── Core API orchestrator
```

## CI/CD Pipeline

**GitHub Actions:**
1. **Build:** Compile .NET 8 + Angular 18
2. **Test:** Unit + Integration tests, code coverage
3. **Security:** SonarQube scan, dependency check
4. **Publish:** Push Docker images to Azure Container Registry
5. **Deploy:**
   - Staging: Auto-deploy every commit to main
   - Production: Manual approval + canary rollout

## Observability

### Logging
- **Serilog** with structured logging
- **Application Insights** for cloud monitoring
- **Decision logs** for AI audit trail

### Metrics
- Tokens used, cost per tender
- Similarity engine accuracy
- Risk scoring variance
- Bid win rate

### Tracing
- Correlation IDs across all requests
- Full request flow from API → modules → database

## Testing Strategy

### Unit Tests
- Services, strategies, validators
- Mock external dependencies
- Fast execution (<1 second/)

### Integration Tests
- Module-to-module communication
- Database interactions (using test database)
- Domain event publishing

### E2E Tests
- Full workflow: Upload → Analyze → Score → Decide
- Selenium for frontend testing
- Real database & API

## When to Extract to Microservices (Phase 2)

**DO NOT extract prematurely.** Wait for specific triggers:

| Trigger | Extract | Effort |
|---------|---------|--------|
| Document parsing CPU >80% for 4+ weeks | DocumentIntelligenceService | 1 week |
| AI processing queue >1000 jobs consistently | AIOrchestrationService | 2 weeks |
| Analytics queries taking >5 seconds | IntelligenceService | 1 week |
| Team splits: separate team owns docs | DocumentIntelligenceService | 2 days (code already modular) |

**Your code structure makes extraction trivial:**
1. Move module folder to new service
2. Create IDocumentService interface (same as internal service interface)
3. Add HTTP client wrapper
4. Update DI registration
5. Deploy as container

**No spaghetti code extraction nightmare.**

## Key Decision: Keep All AI/ML Sophistication in Monolith

Where others might say "extract AI to microservice early," we say:
- ✓ **Keep AIOrchestrator, RuleEngine, SimilarityEngine in monolith** (Phase 1)
- ✓ **Achieve full MVP with all features** (Phase 1)
- ✓ **Extract ONLY when specific scaling trigger hits** (Phase 2+)
- ✓ **Code already modular, extraction is trivial** (Phase 2+)

**Why:** AI workflows are experimental in Phase 1. Moving them to separate service = deployment friction for every prompt change. Not worth it until scale demands it.

## Success Metrics (Phase 1)

- ✓ Full tender workflow end-to-end
- ✓ MVP delivered in 3-4 months
- ✓ Similarity engine 87%+ accuracy
- ✓ <3 sec dark theme load time
- ✓ Small team (3-4) shipping fast
- ✓ Code structure enables Phase 2 extraction
- ✓ Zero "now we have 13 services to debug" headaches

---

**This is pragmatic architecture for learning and iteration.** Not premature distributed complexity.
