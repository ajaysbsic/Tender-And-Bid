# TABMS Module Boundaries & Responsibilities

## Domain-Driven Design (DDD) Organization

Each module is a separate domain with **clear boundaries** and **single responsibility**. Modules communicate via:
1. **Direct injection** (synchronous within process)
2. **Domain events** (async pub-sub, within monolith)
3. **Repositories** (shared database, RLS for isolation)

---

## 13 Domain Modules

### 1. DocumentIntelligence Module
**Responsibility:** Parse, extract, and index tender documents.

**Inputs:**
- Raw PDF/Word document file
- OCR configuration (Azure, AWS, open-source)

**Outputs:**
- Structured document metadata (title, size, pages, upload date)
- Extracted text + sections (clauses, requirements, terms)
- Document embeddings (Phase 2: semantic search)
- DomainEvent: `DocumentParsedEvent`

**Key Services:**
- `IDocumentParserService` - Parse document
- `IOCRStrategy` - Factory pattern for different OCR providers
- `IDocumentRepository` - Store/retrieve documents

**Database Tables:**
- `Tender` (TenderId, DocumentId, TenantId)
- `Document` (DocumentId, TenderId, FileName, UploadedAt)
- `Clause` (ClauseId, DocumentId, ClauseText, Type) // "Term", "Condition", "Requirement"
- `DocumentMetadata` (DocumentId, PageCount, Size, ExtractedAt)

**Interfaces with:**
- ✓ DocumentParsedEvent → TenderAnalysis module
- ✓ DocumentParsedEvent → Intelligence module (for similarity search)

---

### 2. TenderAnalysis Module
**Responsibility:** Analyze tender scope, requirements, and fit assessment.

**Inputs:**
- Tender document (from DocumentIntelligence)
- Product/service the company offers
- Historical tender data

**Outputs:**
- Scope summary (what is being procured)
- Detailed AI‑generated narrative summary (2–3 pages) describing scope, risks, requirements, and notable clauses
- Requirements breakdown (qty, specs, timeline)
- Fit assessment (does company have capability)
- Recommendation score
- DomainEvent: `TenderAnalyzedEvent`

**Key Services:**
- `ITenderAnalysisService` - Analysis orchestrator
- `IScopeAnalysisService` - Extract scope from document
- `IRequirementsMatchingService` - Match against company capabilities
- `ITenderRepository` - CRUD

**Database Tables:**
- `Tender` (TenderId, TenantId, ProjectName, Budget, DeadlineDate, Status)
- `TenderScope` (ScopeId, TenderId, Description, Value)
- `TenderRequirement` (RequirementId, ScopeId, RequirementText, Mandatory)

**Interfaces with:**
- ✗ Autonomous module
- ✓ Outputs feed into: ComplianceEngine, RiskEngine, CostEstimation

---

### 3. ComplianceEngine Module
**Responsibility:** Evaluate tender against compliance rules (country/contract/industry specific).

**Inputs:**
- Tender details (from TenderAnalysis)
- Compliance matrix (rules, regulations)
- Country/region context (LOTAM)
- Rule engine (configurable)

**Outputs:**
- Deviation list: [{ RuleId, Severity, CostImpact }]
- Compliance score (0-100)
- DomainEvent: `DeviationsFoundEvent`

**Key Services:**
- `IComplianceStrategy` - Strategy pattern for different compliance rules
- `IComplianceMatrixService` - Load & apply rules
- `IRuleEngineService` - Execute rules (shared AI service)
- `IComplianceRepository` - Store deviations

**Database Tables:**
- `ComplianceMatrix` (MatrixId, CountryCode, RuleData)
- `Deviation` (DeviationId, TenderId, RuleId, Severity, CostImpact)
- `RuleDefinition` (RuleId, Description, Applicability, CostImpact)

**Interfaces with:**
- ✓ Inputs: TenderAnalysis
- ✓ Outputs: DeviationsFoundEvent → RiskEngine, Dashboard

---

### 4. FeasibilityTracker Module
**Responsibility:** Technical feasibility assessment (delivery timeline, capacity, resources).

**Inputs:**
- Tender details & timeline
- Company capacity (headcount, equipment)
- Past project data (duration, success rate)

**Outputs:**
- Technical feasibility score
- Resource requirement estimate
- Critical risks (capacity constraints)
- Timeline assessment
- DomainEvent: `FeasibilityAssessedEvent`

**Key Services:**
- `IFeasibilityAssessmentService` - Orchestrator
- `ICapacityAnalysisService` - Check if company can deliver
- `IResourcePlanningService` - Estimate resource needs

**Database Tables:**
- `FeasibilityAssessment` (AssessmentId, TenderId, FeasibilityScore)
- `ResourceRequirement` (RequirementId, AssessmentId, ResourceType, Quantity)

**Interfaces with:**
- ✓ Inputs: TenderAnalysis
- ✓ Outputs: RiskEngine, CostEstimation, DecisionEngine

---

### 5. CostEstimation Module
**Responsibility:** Calculate project cost & pricing strategy.

**Inputs:**
- Bill of Materials (BOM)
- Company cost data (labor rates, material costs, overhead)
- Pricing strategy (markup %, margin target)
- Market comparison

**Outputs:**
- Project cost estimate
- Recommended bid price
- Cost breakdown (materials, labor, logistics, overhead)
- Margin percentage
- DomainEvent: `CostEstimationCompletedEvent`

**Key Services:**
- `IPricingStrategy` - Strategy pattern for different pricing approaches
- `ICostCalculationService` - Execute cost model
- `IPricingStrategyFactory` - Select appropriate strategy
- `ICostRepository` - Store estimates

**Database Tables:**
- `BOM` (BOMID, TenderId, ItemList)
- `CostSheet` (CostSheetId, TenderId, ProjectCost, ProposedPrice, Margin)
- `CostBreakdown` (BreakdownId, CostSheetId, Category, Amount)

**Interfaces with:**
- ✓ Inputs: TenderAnalysis, FeasibilityTracker
- ✓ Outputs: CostEstimationCompletedEvent → DecisionEngine, Dashboard

---

### 6. RiskEngine Module
**Responsibility:** Identify, score, and mitigate risks.

**Inputs:**
- Tender deviations (from ComplianceEngine)
- Cost estimate (from CostEstimation)
- Feasibility gaps (from FeasibilityTracker)
- Historical project risks
- External risk data (market trends, supplier risks)

**Outputs:**
- Risk scoring (0-100)
- Risk categories:. "Technical", "Financial", "Commercial"
- Mitigation actions & owners
- DomainEvent: `RiskAssessmentCompletedEvent`

**Key Services:**
- `IRiskScoringStrategy` - Strategy for different risk models
- `IRiskAssessmentService` - Orchestrator
- `IRiskRepository` - Store assessments

**Database Tables:**
- `RiskAssessment` (AssessmentId, TenderId, OverallScore)
- `RiskCategory` (CategoryId, AssessmentId, Category, Score, Description)
- `MitigationAction` (ActionId, CategoryId, ActionText, Owner, DueDate, Status)

**Interfaces with:**
- ✓ Inputs: ComplianceEngine, CostEstimation, FeasibilityTracker
- ✓ Outputs: RiskAssessmentCompletedEvent → DecisionEngine, Dashboard

---

### 7. DecisionEngine Module
**Responsibility:** Recommend bid/no-bid decision with justification.

**Inputs:**
- All previous scores: compliance, cost, feasibility, risk
- Similarity score (from Intelligence module)
- Corporate strategy (win probability target, margin target)
- Historical bid success data

**Outputs:**
- Bid recommendation: "Bid" | "No Bid" | "Hold"
- Win probability (0-100%)
- Justification & key factors
- DomainEvent: `BidDecisionMadeEvent`

**Key Services:**
- `IBidScoringStrategy` - Strategy for bid/no-bid logic
- `IBidDecisionService` - Execute decision logic
- `IBidRepository` - Store decisions

**Database Tables:**
- `BidDecision` (DecisionId, TenderId, Recommendation, WinProbability, Justification)
- `ScoringFactor` (FactorId, DecisionId, FactorName, Weight, Score)

**Interfaces with:**
- ✓ Inputs: All other modules
- ✓ Outputs: BidDecisionMadeEvent → Dashboard, Audit, Timeline

---

### 8. DashboardAnalytics Module
**Responsibility:** Real-time dashboard, KPIs, and reporting.

**Inputs:**
- All domain events (DocumentParsed, DeviationsFound, CostEstimated, etc.)
- Historical tender data
- User watches specific tenders (SignalR)

**Outputs:**
- Real-time dashboard updates (SignalR)
- KPIs: bid rate, win rate, avg margin, cycle time
- Reports: PDF export, trend analysis
- Drill-down capability

**Key Services:**
- `IDashboardService` - KPI calculation
- `IReportService` - Report generation
- `IDashboardRepository` - Query aggregated data

**Database Tables:**
- `DashboardMetric` (MetricId, TenderId, MetricType, Value, CalculatedAt)
- Facts/dimensions for analytics (snowflake schema in Phase 2)

**Interfaces with:**
- ✓ Inputs: All domain events
- ✓ SignalR hub: JobStatusHub (real-time push to frontend)

---

### 9. Intelligence Module (Historical)
**Responsibility:** Analyze historical tenders, similarity matching, pattern recognition.

**Inputs:**
- Current tender (document + metadata)
- Archive of past tenders
- Win/loss data

**Outputs:**
- Similar tenders: [{ TenderId, SimilarityScore, WinLoss }]
- Historical WinRate for similar tenders
- Lessons learned
- DomainEvent: `SimilarityAnalyzedEvent`

**Key Services:**
- `ISimilarityEngineService` - Vector search / TF-IDF
- `IHistoricalAnalysisService` - Win/loss pattern
- `IIntelligenceRepository` - Query history

**Database Tables:**
- `TenderSimilarity` (SimilarityId, CurrentTenderId, HistoricalTenderId, Score)
- `TenderEmbedding` (EmbeddingId, TenderId, Vector) // Phase 2: SQL Server vectors

**Interfaces with:**
- ✓ Inputs: DocumentIntelligence, TenderAnalysis
- ✓ Outputs: SimilarityAnalyzedEvent → DecisionEngine, Dashboard

---

### 10. StandardsLibrary Module
**Responsibility:** Maintain library of industry standards (IEC, ISO, local regulations).

**Inputs:**
- Standards database (IEC 61508, ISO 27001, etc.)
- Country-specific regulations
- Company compliance standards

**Outputs:**
- Standard details: document, scope, applicability
- Required certifications
- Compliance checklist
- No domain events (read-only lookup)

**Key Services:**
- `IStandardsLibraryService` - Retrieve standards
- `IStandardsRepository` - CRUD

**Database Tables:**
- `Standard` (StandardId, Code, Title, Type, Description)
- `StandardRequirement` (RequirementId, StandardId, RequirementText)

**Interfaces with:**
- ✓ Used by: ComplianceEngine, RiskEngine

---

### 11. Timeline Module
**Responsibility:** Track deadlines, milestones, critical path.

**Inputs:**
- Tender deadline
- Internal decision deadline
- Project timeline (from FeasibilityTracker)
- Bid submission deadline

**Outputs:**
- Milestone tracker
- Days to deadline
- Critical path (Phase 2: Gantt chart)
- Alerts (deadline approaching)
- No domain events (tracking only)

**Key Services:**
- `ITimelineService` - Milestone management
- `ITimelineRepository` - Store milestones

**Database Tables:**
- `Timeline` (TimelineId, TenderId, Milestone, ScheduledDate, ActualDate, Status)

**Interfaces with:**
- ✓ Inputs: BidDecisionMadeEvent
- ✓ Outputs: Alert to Dashboard

---

### 12. Auth Module
**Responsibility:** Authentication, authorization, user/role management.

**Inputs:**
- Login credentials (or SSO token)
- User roles (Admin, Analyst, Reviewer, Finance)
- Permission requests

**Outputs:**
- JWT token (with tenant, user, role claims)
- RBAC enforcement (which features user can access)
- Audit trail (who did what)

**Key Services:**
- `IAuthService` - Login, token generation
- `IRoleService` - RBAC
- `IUserRepository` - User & role CRUD

**Database Tables:**
- `User` (UserId, Email, PasswordHash, TenantId, IsActive)
- `Role` (RoleId, Name, Description)
- `Permission` (PermissionId, RoleId, Resource, Action)
- `UserRole` (UserId, RoleId, TenantId)

**Interfaces with:**
- ✓ All modules use AuthModule for authorization
- ✓ Middleware: AuthenticationMiddleware, AuthorizationMiddleware

---

### 13. Audit Module
**Responsibility:** Event logging, audit trail, compliance logging.

**Inputs:**
- All domain events
- User actions (login, data export, rule changes)
- System actions (job completion, error)
- AI decisions (from AIOrchestrator)

**Outputs:**
- Immutable audit log
- Compliance report (who accessed what, when)
- Decision justification log

**Key Services:**
- `IAuditService` - Log events
- `IAuditRepository` - Query audit logs

**Database Tables:**
- `AuditLog` (LogId, EventType, UserId, TenantId, Timestamp, Details, ImpactedEntity)
- `AIDecisionLog` (DecisionLogId, UseCase, Prompt, Response, Confidence, Feedback)

**Interfaces with:**
- ✓ Inputs: All modules log via IAuditService

---

## AI/ML Core Services (Shared, Not Modules)

### AIOrchestrator Service
**Central hub** for all AI calls. No direct OpenAI calls from modules.

```csharp
public interface IAIOrchestrator
{
    Task<AIResponse> ExecuteAsync(AIRequest request, string tenantId);
    Task LogDecisionAsync(AIDecisionLog decision);
}
```

### RuleEngine Service
**Database-driven** business logic. LOTAM-ready.

```csharp
public interface IRuleEngineService
{
    Task<RuleEvaluationResult> EvaluateAsync(string ruleSetId, Dictionary<string, object> context);
}
```

### SimilarityEngine Service
**Tender comparison** using TF-IDF + caching.

```csharp
public interface ISimilarityEngineService
{
    Task<double> CalculateSimilarityAsync(Guid tenderId1, Guid tenderId2);
    Task<List<SimilarTender>> FindSimilarAsync(Guid tenderId, int topN = 5);
}
```

### BackgroundJobProcessor
**Async workflows** via Hangfire.

```csharp
public interface IBackgroundJobService
{
    string ScheduleAsync<T>(Expression<Func<T, Task>> method, TimeSpan delay);
    void Enqueue<T>(Expression<Func<T, Task>> method);
}
```

### FeatureToggleService
**Gradual rollout** and A/B testing.

```csharp
public interface IFeatureToggleService
{
    bool IsEnabled(string featureName, string tenantId);
    bool IsEnabledForUser(string featureName, string userId);
}
```

### ObservabilityService
**Decision logs** and metrics.

```csharp
public interface IObservabilityService
{
    Task LogDecisionMetricsAsync(string moduleId, Dictionary<string, object> metrics);
    Task LogAITokenUsageAsync(string useCase, int tokenCount, double cost);
}
```

---

## Module Communication Pattern

### Synchronous (Direct Injection)
```csharp
public class TenderAnalysisService
{
    private readonly IComplianceStrategy _complianceStrategy;
    
    public async Task<TenderAnalysisResult> AnalyzeAsync(Guid tenderId)
    {
        // Direct call within monolith (no HTTP)
        var complianceResult = await _complianceStrategy.EvaluateAsync(tenderId);
        return new TenderAnalysisResult { /* ... */ };
    }
}
```

### Asynchronous (Domain Events)
```csharp
// 1. Publish event
await _domainEventPublisher.PublishAsync(
    new DocumentParsedEvent { DocumentId = doc.Id, ... }
);

// 2. Other module subscribes
public class TenderAnalysisEventHandler : IDomainEventHandler<DocumentParsedEvent>
{
    public async Task HandleAsync(DocumentParsedEvent @event)
    {
        // Triggered when document is parsed
        await _tenderAnalysisService.AnalyzeDocumentAsync(@event.DocumentId);
    }
}
```

---

## Multi-Tenancy Enforcement

**Every entity has `TenantId`:**
```csharp
public class Tender
{
    public Guid TenderId { get; set; }
    public string TenantId { get; set; } // Tenant isolation
    public string ProjectName { get; set; }
    // ...
}
```

**Global query filter (automatic):**
```csharp
// All queries automatically filtered by tenant
modelBuilder.Entity<Tender>()
    .HasQueryFilter(t => t.TenantId == _currentTenantId);
```

**Row-level security in SQL:**
```sql
CREATE SECURITY POLICY FilterTendersByTenant
ADD FILTER PREDICATE dbo.TenantFilter(TenantId)
ON dbo.Tender
WITH (STATE = ON);
```

---

## Phase 2: Extraction Boundaries

When document parsing saturates CPU/memory:
```
Extract: DocumentIntelligence → DocumentIntelligenceService (microservice)
Keep in Monolith: All other modules
Connection: HTTP client wrapper implements same IDocumentRepository interface
```

**Your module boundaries make this trivial** (no spaghetti refactoring).

---

## Success Metrics

✓ Each module is independently testable  
✓ Clear input/output contracts  
✓ Minimal inter-module dependencies  
✓ Every module owns its data (no shared tables except audit)  
✓ Phase 2 extraction requires zero architectural changes  
✓ Small team owns separate modules  

