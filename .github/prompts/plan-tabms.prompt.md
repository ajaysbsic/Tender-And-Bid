# TABMS: Tender Analysis & Bid Management System — Complete Implementation Plan

**TL;DR**
Build a layered, modular .NET 8 platform with 13 independent microservices (Document, Scope, Compliance, Feasibility, Cost, Risk, Timeline, Standards, BidDecision, Dashboard, Intelligence, Auth, Audit) + 3 new critical AI/ML services (AIOrchestration, BackgroundJob, RuleEngine, SimilarityEngine), each with Presentation/Application/Domain/Data layers. Pair with Angular 18 dark-theme SPA with micro-animations. Deploy on Azure Container Apps with SQL Server multi-tenant isolation. **Critical:** Include AI orchestration layer, async processing, prompt versioning, document intelligence, vector embeddings, configurable rule engine, observability, feature toggles, knowledge graph DB design, and AI security from day-1. Phase 1 (6-9 months) delivers full tender workflow + tendency similarity engine. Phase 2 adds LOTAM intelligence with Abstract Factory. Enables country-agnostic extensibility.

---

## 🔴 CRITICAL: AI/ML Infrastructure Requirements (Phase 1, Day-1)

### Why These Matter
Your system's core operations are AI-driven & heavy:
- PDF parsing + OCR (blocking without async)
- Clause extraction via OpenAI (expensive, needs optimization)
- Risk scoring algorithms (need flexibility + configuration)
- Historical tender comparison (requires embeddings)
- Background processing (Hangfire/Service Bus)

**Architectural Decision:** Build AI orchestration layer from day-1 to prevent "AI chaos" as system grows.

### 10 Critical Requirements

#### ✅ 1. Async Processing + Background Job Processor (CRITICAL)
- **Why:** PDF parsing, OCR, AI analysis, risk scoring block UI without async.
- **Implementation (Day-1):**
  - **Hangfire** for local dev (simpler, single-machine, built into docker-compose)
  - **Azure Service Bus** for cloud (scalable, persistent, multi-machine)
  - **Job Status Tracking:** Send real-time updates to Angular UI via SignalR
  - **Job Types:** ParseDocumentJob, ExtractClausesJob, ScoreTendersJob, GenerateSimilarityJob
- **Database:** JobScheduleLog table tracks execution, retry count, status, completion time
- **Benefits:** 
  - UI never blocks; users see "Processing..." with live progress
  - Scale horizontally (multiple workers consume jobs)
  - Resiliency (failed jobs auto-retry with exponential backoff)

#### ✅ 2. AI Orchestration Service (VERY IMPORTANT)
- **Why:** Controllers calling OpenAI directly = chaos at scale (no versioning, cost control, retry logic, security)
- **New Shared Service:** TABMS.AIOrchestrationService (not a microservice; shared library used by all services)
  - **Never call OpenAI from controllers.** Always route through orchestrator.
  - **Components:**
    - Prompt template management (version control for prompts = competitive advantage)
    - Token usage tracking (cost monitoring per tenant, per feature)
    - Retry logic with exponential backoff
    - Response normalization (standardize clause extraction across models)
    - Caching (cache expensive clause extractions)
    - Model switching (GPT-4 vs GPT-3.5 routing based on complexity)
    - Rate limiting & cost control per tenant
    - Security guards (prompt injection, PII detection, response validation)

#### ✅ 3. Prompt Versioning + Evaluation Store
- **Why:** Your system's IP = prompts. Don't lose them or risk inconsistency.
- **Database Tables:**
  - `PromptTemplate` (template_id, feature_name, prompt_text, created_date, is_active)
  - `PromptVersion` (version_id, template_id, prompt_text, version_number, model, created_date)
  - `PromptEvaluation` (eval_id, version_id, evaluation_score, accuracy_percent, user_rating, feedback, test_date)
  - `PromptModelMetadata` (model, max_tokens, cost_per_1k, temperature, top_p)
- **Workflow:**
  - Prompt engineer creates new version → stored in DB with version number
  - A/B test: 50% users get v1, 50% get v2
  - Track accuracy scores for each version
  - Rollback if v2 accuracy drops
- **Benefits:**
  - A/B test prompts (different versions for different tenants)
  - Track accuracy over time
  - Rollback to previous prompts if needed
  - Enable continuous improvement process
  - Avoid losing institutional knowledge

#### ✅ 4. Document Intelligence Layer (Structured Metadata)
- **Why:** Raw blobs don't help. Structured metadata enables semantic search + RAG.
- **Database Tables:**
  - `DocumentMetadata` (document_id, parsed_sections, keyword_index, summary_embedding, extraction_confidence)
  - `ClauseEmbedding` (clause_id, clause_text, embedding_vector, embedding_model, created_date)
  - `KeywordIndex` (document_id, keyword, frequency, pos_tags for NLP)
  - `SemanticIndex` (document_id, topic, entities, relationships)
- **Storage:** Raw files in Blob Storage; structured metadata in SQL Server
- **Benefits:**
  - Enable future semantic search ("Find all tenders with similar warranty clauses")
  - Support RAG (Retrieval Augmented Generation) later
  - Enable clause-level analytics
  - Enable risk pattern detection across clause types

#### ✅ 5. Vector Database (Small Start, Huge Impact)
- **Options:**
  - **SQL Server + Vector Extension** (simplest, integrated): `VARBINARY(MAX)` for 1536-dim OpenAI embeddings
  - **Azure Cognitive Search** (managed, if scaling beyond 1M embeddings)
  - **Lightweight: Chroma** (local vector store for dev)
- **Use Cases (Day-1):**
  - Store clause embeddings from OpenAI (text-embedding-3-small model)
  - Enable semantic similarity between clauses ("Find clauses similar to this warranty clause")
  - Enable semantic tender similarity (see Bonus section)
  - Historical tender comparison ("This RFQ is 92% similar to Tender X from 6 months ago")
- **SQL Server Setup:**
  ```sql
  CREATE TABLE ClauseEmbedding (
    embedding_id BIGINT PRIMARY KEY,
    clause_id BIGINT NOT NULL,
    clause_text NVARCHAR(MAX),
    embedding_vector VARBINARY(MAX), -- 1536 dims = ~6KB
    embedding_model VARCHAR(50), -- e.g., "text-embedding-3-small"
    created_date DATETIME2,
    FOREIGN KEY (clause_id) REFERENCES Clause(clause_id),
    INDEX idx_clause_embedding NONCLUSTERED (clause_id)
  );
  ```

#### ✅ 6. Configurable Rule Engine (No Hardcoding)
- **Why:** Risk scoring, bid/no-bid logic, eligibility scoring, margin thresholds are business logic, not code.
- **Database Tables:**
  - `RuleDefinition` (rule_id, rule_name, rule_type, condition_json, action_json, priority, is_active, version)
  - `RuleContext` (context_id, rule_id, country, client_type, industry, effective_from, effective_to)
  - `RuleAuditLog` (log_id, rule_id, version, changed_by, changed_date, change_reason)
- **Example Rule (JSON):**
  ```json
  {
    "rule_id": "risk_scoring_technical",
    "rule_type": "risk_scoring",
    "condition": {"customization_required": true, "feasibility_risk": "high"},
    "action": {"add_technical_risk_score": 25, "set_confidence": 0.8},
    "country": "SA",
    "effective_from": "2026-01-01"
  }
  ```
- **Benefits:**
  - Change risk weights without redeployment
  - Add Saudi-specific rules later (Phase 2) without code changes
  - Enable per-tenant customization
  - Audit trail of all rule changes

#### ✅ 7. Observability & Audit Intelligence (AI Decision Logs)
- **Why:** Enterprise adoption requires transparency. "Why did the system recommend 'No Bid'?"
- **Database Tables:**
  - `AIDecisionLog` (log_id, tender_id, decision_type, model_used, prompt_version, response_text, confidence_score, tokens_used, cost, created_date)
  - `RiskScoringExplanation` (log_id, risk_category, score, contributing_factors []JSON, mitigations_suggested []JSON)
  - `UserActionAudit` (log_id, user_id, action, entity_id, before_state, after_state, timestamp)
  - `ModelConfidenceScore` (log_id, prediction_confidence, uncertainty_level, explanation)
- **Frontend Widget:** "Why? Explain this decision" button → shows contributing factors + model confidence + rule applied
- **Benefits:**
  - Build trust with C-suite; explain AI decisions
  - Enable continuous improvement (identify low-confidence decisions)
  - Regulatory compliance (audit trail for all decisions)
  - Identify bias in AI models

#### ✅ 8. Feature Toggle Framework (Rollout Safety)
- **Why:** You plan LOTAM, country-specific rules, negotiation AI, competitor pricing AI. Need safe rollout.
- **Implementation:**
  - Use **LaunchDarkly** (recommended, SaaS) or **Microsoft FeatureManagement (.NET)**
  - **Feature Flags:**
    - `feature:lotam_eligibility_check` (Phase 2 Saudi-specific)
    - `feature:competitor_price_estimation` (Future)
    - `feature:negotiation_ai` (Future)
    - `feature:semantic_tender_search` (Phase 1.5)
    - `feature:dark_theme` (Frontend)
  - **Rollout Strategy:**
    - Enable for 10% of users → 50% → 100%
    - Enable per tenant
    - A/B test different rule engine versions
    - Instant rollback if metrics drop
- **Database (if self-hosted):**
  - `FeatureFlag` (flag_id, flag_name, enabled_percent, rollout_strategy, created_date)
  - `FeatureFlagAudit` (audit_id, flag_id, action, changed_by, changed_date)
- **Benefits:**
  - Deploy to production without risk
  - Instant rollback
  - Measure impact of new features
  - Test in production safely

#### ✅ 9. Knowledge Graph Mindset (DB Relationships for Future)
- **Why:** Design relationships now so future predictive analytics + graph modeling is easy.
- **Relationships to Design:**
  - `Vendor ↔ Tender` (which vendors bid on which tenders + win rates)
  - `Clause ↔ Risk` (which clauses correlate with high risk)
  - `Clause ↔ Standard` (clause → IEC/ISO mapping)
  - `Client ↔ Outcome` (client type → bid win/loss patterns)
  - `Tender ↔ Tender` (similarity links for recommendations)
  - `Risk ↔ Mitigation` (which mitigations reduce specific risks)
- **Future Query Examples (Graph Thinking):**
  - "Vendors from Industry X have 30% higher success rate with Payment Term Y"
  - "Clients in Construction sector with Budget > $2M favor Vendors with Certification Z"
  - "Clauses similar to this one correlate with high political risk"
- **Benefits:**
  - Enable future graph analytics
  - Predictive bidding models
  - Anomaly detection
  - Recommendation engines
- **Note:** Start with relational tables; convert to graph DB query (Neo4j, Cosmos Graph) later if needed

#### ✅ 10. Security for AI Apps (Often Overlooked)
- **Why:** LLMs can be exploited. Enterprise requires guardrails.
- **Implementations:**
  - **Prompt Injection Guard:** Validate user inputs before sending to OpenAI
    - Detect if user tries to override system prompts in file content
    - Use input sanitization + regex patterns + ML-based detection
  - **PII Detection:** Flag documents containing PII; mask before sending to OpenAI
    - Tools: Azure Cognitive Services PII detector or open-source SpaCy
    - Scan for: SSN, credit card, passport numbers, email addresses, phone numbers
  - **AI Response Validation:** Never trust OpenAI output directly
    - Validate JSON structure, field types, value ranges
    - Check for offensive/inappropriate content (use content moderation API)
    - Verify response relevance to input query
  - **Output Filtering:** Redact sensitive data from AI responses before frontend display
    - Example: Risk log should not expose vendor names if marked confidential
    - Enforce data-level authorization
  - **Cost Control:** Set per-tenant token quotas; prevent runaway OpenAI bills
- **Benefits:**
  - Enterprise-grade security for AI
  - Compliance with data protection (GDPR, etc.)
  - Prevent adversarial attacks
  - Cost predictability

#### ⭐ BONUS: Tender Similarity Engine (Day-1 Lite Version)
- **Why:** MASSIVE differentiator. "This RFQ is 92% similar to Tender X; they chose Vendor Y and paid $Z"
- **Day-1 Implementation (Lightweight):**
  - Keyword similarity (TF-IDF) → quick, no heavy computation
  - Clause type overlap (count matching clause types)
  - Spec overlap (count matching specs)
  - Past margin comparison (if similar, margin ≈ historical ± std dev)
  - Database: `TenderSimilarityIndex` stores pre-computed scores
- **Example Output:** "Similar to 12 past tenders (avg margin: 18%, std dev: 2%, win rate: 72%)"
- **Phase 2 Enhancement:** Add semantic similarity using embeddings
  - Use clause embeddings to find semantically similar tenders
  - Accuracy improves from 85% to 95%
- **Benefits:**
  - Reduce estimation time by 40% ("Use similar tender as baseline")
  - Risk scoring informed by historical outcomes
  - Win probability based on similar past tenders
  - Proposal template reuse
  - Margin prediction with confidence interval
  - **Competitive advantage:** No competitor does this well

---

## Architecture: Layered Modular Design + AI ML Infrastructure

### Core Services (13 Domain + Infrastructure)

**Domain Services (11):**
1. DocumentService (Parse, OCR, AI extraction)
2. ScopeAnalysisService (Spec breakdown)
3. ComplianceService (Deviation detection)
4. FeasibilityService (Technical assessment)
5. CostEstimationService (Pricing)
6. RiskAssessmentService (Risk scoring)
7. TimelineService (Deadline management)
8. StandardsLibraryService (IEC/ISO database)
9. BidDecisionService (Bid/No-Bid engine)
10. DashboardService (KPIs, reporting)
11. IntelligenceService (Historical analytics)

**Infrastructure Services (2):**
12. AuthService (JWT + RBAC)
13. AuditService (Event sourcing logs)

**NEW: AI/ML Services (4):**
14. AIOrchestrationService (not a microservice; shared library: prompt mgmt, token tracking, security, caching, routing)
15. BackgroundJobService (Hangfire/Service Bus job processor)
16. RuleEngineService (Configurable business rules)
17. SimilarityEngineService (Tender comparison + margin prediction)

**Total: 17 services/libraries (13 original domain + infrastructure + 4 new AI/ML)**

### Layered Architecture Per Service

```
TABMS.DocumentService/
├── src/
│   ├── Presentation/                 ← HTTP controllers, DTOs
│   │   ├── Controllers/
│   │   └── Dtos/
│   ├── Application/                  ← Use cases, orchestration, strategies
│   │   ├── Services/
│   │   ├── Factories/
│   │   ├── Strategies/
│   │   └── UseCases/
│   ├── Domain/                       ← Business logic, domain models, events
│   │   ├── Entities/
│   │   ├── ValueObjects/
│   │   ├── Services/
│   │   └── Events/
│   ├── Data/                         ← Repositories, EF Core, migrations
│   │   ├── Repositories/
│   │   ├── Context/
│   │   └── Migrations/
│   └── Program.cs
```

---

## Complete Scaffolding Structure

```
Tender-Bid-Management-System/          ← monorepo root
│
├── backend/                           ← All .NET 8 services (17 total)
│   │
│   ├── API GATEWAY
│   ├── TABMS.ApiGateway/              ← Ocelot routing
│   │   ├── src/
│   │   │   ├── Presentation/
│   │   │   ├── Middleware/
│   │   │   └── Program.cs
│   │   ├── Dockerfile
│   │   └── TABMS.ApiGateway.csproj
│   │
│   ├── DOMAIN SERVICES (11)
│   ├── TABMS.DocumentService/         ← Module 1: Upload & AI Parsing
│   │   ├── src/
│   │   │   ├── Presentation/
│   │   │   ├── Application/ (with Factories for OCR, AI engines)
│   │   │   ├── Domain/
│   │   │   └── Data/
│   │   ├── Dockerfile
│   │   └── TABMS.DocumentService.csproj
│   │
│   ├── TABMS.ScopeAnalysisService/    ← Module 2: Spec & Scope
│   ├── TABMS.ComplianceService/       ← Module 3: Strategy pattern for LOTAM (Phase 2)
│   ├── TABMS.FeasibilityService/      ← Module 4: Technical assessment
│   ├── TABMS.CostEstimationService/   ← Module 5: Strategy for pricing (generic + region-specific)
│   ├── TABMS.RiskAssessmentService/   ← Module 6: Strategy for risk scoring (LOTAM-ready)
│   ├── TABMS.TimelineService/         ← Module 7: Deadline management
│   ├── TABMS.StandardsLibraryService/ ← Module 8: Standards library
│   ├── TABMS.BidDecisionService/      ← Module 9: Strategy for bid scoring
│   ├── TABMS.DashboardService/        ← Module 10: KPIs, reporting
│   ├── TABMS.IntelligenceService/     ← Module 11: Historical analytics
│   │
│   ├── INFRASTRUCTURE SERVICES (2)
│   ├── TABMS.AuthService/             ← JWT + multi-tenant RBAC
│   │   ├── src/ (Presentation/Application/Domain/Data layers)
│   │   ├── Dockerfile
│   │   └── TABMS.AuthService.csproj
│   │
│   ├── TABMS.AuditService/            ← Event sourcing audit logs
│   │   ├── src/ (Presentation/Application/Domain/Data layers)
│   │   ├── Dockerfile
│   │   └── TABMS.AuditService.csproj
│   │
│   ├── SHARED LIBRARIES (Core AI/ML Infrastructure)
│   ├── shared/
│   │   ├── TABMS.Shared/
│   │   │   ├── Models/
│   │   │   ├── Exceptions/ (PromptInjectionException, TokenQuotaException, etc.)
│   │   │   ├── Enums/ (RuleType, JobType, FeatureFlagKey)
│   │   │   └── Constants/
│   │   │
│   │   ├── TABMS.AIOrchestrationService/ ← CRITICAL: Central AI orchestration
│   │   │   ├── Orchestration/
│   │   │   │   ├── IAIOrchestrator.cs
│   │   │   │   └── AIOrchestrator.cs (Main entry point, NO direct OpenAI calls from controllers)
│   │   │   ├── PromptManagement/
│   │   │   │   ├── IPromptTemplateService.cs
│   │   │   │   ├── PromptVersioning.cs
│   │   │   │   └── PromptCache.cs
│   │   │   ├── TokenTracking/
│   │   │   │   └── ITokenUsageService.cs (Cost monitoring per tenant)
│   │   │   ├── ModelRouting/
│   │   │   │   └── IModelRouter.cs (GPT-4 vs GPT-3.5 selection)
│   │   │   ├── ResponseNormalization/
│   │   │   │   └── IResponseNormalizer.cs
│   │   │   ├── Security/
│   │   │   │   ├── IPromptInjectionGuard.cs
│   │   │   │   ├── IPiiDetector.cs
│   │   │   │   └── IResponseValidator.cs
│   │   │   ├── Retry/
│   │   │   │   └── IRetryPolicy.cs (Exponential backoff)
│   │   │   ├── Caching/
│   │   │   │   └── IResponseCache.cs
│   │   │   └── TABMS.AIOrchestrationService.csproj
│   │   │
│   │   ├── TABMS.AIService/ ← Enhanced
│   │   │   ├── VectorManagement/
│   │   │   │   ├── IVectorStore.cs
│   │   │   │   ├── SqlServerVectorStore.cs (SQL Server vector extension)
│   │   │   │   └── EmbeddingCache.cs
│   │   │   └── Prompts/
│   │   │       └── PromptTemplates/ (Version-controlled prompt definitions)
│   │   │
│   │   ├── TABMS.Infrastructure/ ← Enhanced
│   │   │   ├── Persistence/
│   │   │   │   ├── RuleDbContext.cs
│   │   │   │   ├── Migrations/
│   │   │   │   └── Queries/ (VectorQueries for similarity search)
│   │   │   ├── BackgroundJobs/
│   │   │   │   ├── IJobScheduler.cs
│   │   │   │   ├── HangfireJobScheduler.cs
│   │   │   │   └── ServiceBusJobScheduler.cs
│   │   │   ├── JobStatusTracking/
│   │   │   │   └── IJobStatusService.cs (SignalR integration)
│   │   │   ├── RuleEngine/
│   │   │   │   ├── RuleDefinition.cs
│   │   │   │   ├── RuleEvaluator.cs
│   │   │   │   └── ConditionParser.cs
│   │   │   ├── Similarity/
│   │   │   │   ├── ITfidfCalculator.cs
│   │   │   │   ├── IVectorComparison.cs
│   │   │   │   └── ISimilarityCache.cs
│   │   │   ├── Observability/
│   │   │   │   ├── IAIDecisionLogger.cs
│   │   │   │   ├── IModelConfidenceTracker.cs
│   │   │   │   ├── IUserAuditLogger.cs
│   │   │   │   └── IRiskScoringExplainer.cs
│   │   │   ├── FeatureFlags/
│   │   │   │   └── IFeatureFlagService.cs (LaunchDarkly / FeatureManagement integration)
│   │   │   ├── SignalR/
│   │   │   │   └── JobStatusHub.cs (Real-time job updates to UI)
│   │   │   └── Caching/
│   │   │       └── RedisCacheService.cs
│   │   │
│   │   ├── TABMS.DomainEvents/ ← Enhanced with AI events
│   │   │   ├── DocumentParsedEvent.cs
│   │   │   ├── AIDecisionMadeEvent.cs
│   │   │   ├── JobCompletedEvent.cs
│   │   │   ├── RuleEvaluatedEvent.cs
│   │   │   ├── SimilarTenderFoundEvent.cs
│   │   │   └── PromptVersionChangedEvent.cs
│   │   │
│   │   └── TABMS.Extensions/ ← DI & common validators
│   │       ├── ServiceCollectionExtensions.cs
│   │       ├── LoggingSetup.cs
│   │       └── Validators/
│   │
│   ├── tests/
│   │   ├── TABMS.Integration.Tests/
│   │   ├── TABMS.Unit.Tests/
│   │   └── TABMS.E2E.Tests/
│   │
│   ├── docker-compose.yml
│   ├── docker-compose.prod.yml
│   ├── RuleEngineConfig.json (Sample rules for different countries)
│   └── Backend.sln
│
├── frontend/                          ← Angular 18 SPA (Dark theme, micro-animations)
│   ├── src/
│   │   ├── app/
│   │   │   ├── core/
│   │   │   │   ├── auth/
│   │   │   │   ├── interceptors/
│   │   │   │   │   └── job-status.interceptor.ts (SignalR for job updates)
│   │   │   │   ├── guards/
│   │   │   │   └── services/
│   │   │   ├── shared/
│   │   │   │   ├── components/
│   │   │   │   │   ├── pagination/
│   │   │   │   │   ├── modals/
│   │   │   │   │   ├── explanation-panel/ ← AI decision explanation
│   │   │   │   │   └── job-status-indicator/ ← Real-time job progress
│   │   │   │   ├── pipes/
│   │   │   │   └── directives/
│   │   │   ├── modules/ ← Lazy-loaded feature modules
│   │   │   │   ├── document-upload/ (With async job tracking)
│   │   │   │   ├── tender-analysis/ (Show "Why?" explanations)
│   │   │   │   ├── scope-analysis/
│   │   │   │   ├── compliance/
│   │   │   │   ├── feasibility/
│   │   │   │   ├── cost-estimation/
│   │   │   │   ├── risk-assessment/ (Risk score with explanation)
│   │   │   │   ├── timeline/
│   │   │   │   ├── standards-library/
│   │   │   │   ├── bid-decision/ (Bid recommendation with confidence)
│   │   │   │   ├── dashboard/ (KPIs with similarity insights)
│   │   │   │   ├── intelligence/ (Similar tenders, margin trends)
│   │   │   │   ├── similar-tenders/ (NEW: Tendency similarity results)
│   │   │   │   └── admin/ (Rule engine management UI)
│   │   │   ├── layout/
│   │   │   └── app.module.ts
│   │   ├── assets/
│   │   │   ├── images/
│   │   │   ├── icons/
│   │   │   └── animations/ (Lottie JSON for micro-interactions)
│   │   ├── styles/
│   │   │   ├── _variables.dark.scss (Dark theme: #1a1a1a, #2d2d2d, bright accents)
│   │   │   ├── _mixins.scss
│   │   │   ├── _animations.scss (Fade-in stagger, slide-up, pulse, hover transitions)
│   │   │   ├── _layout.scss
│   │   │   ├── _components.scss
│   │   │   └── main.scss
│   │   ├── environments/
│   │   └── main.ts
│   ├── angular.json
│   ├── tsconfig.json
│   ├── package.json (Angular Material, Lottie, Dark theme libs, SignalR client)
│   ├── Dockerfile
│   ├── nginx.conf
│   └── .nxrc.json (optional)
│
├── infrastructure/
│   ├── docker/
│   │   ├── compose-local.yml (Includes Hangfire, PostgreSQL for jobs)
│   │   ├── compose-prod.yml
│   │   └── scripts/
│   │
│   ├── azure/
│   │   ├── bicep/
│   │   │   ├── main.bicep
│   │   │   ├── modules/
│   │   │   │   ├── containerapp.bicep
│   │   │   │   ├── sqlserver.bicep
│   │   │   │   ├── blobstorage.bicep
│   │   │   │   ├── keyvault.bicep
│   │   │   │   ├── servicebus.bicep
│   │   │   │   ├── redis.bicep
│   │   │   │   ├── signalr.bicep (NEW: For job status hubs)
│   │   │   │   └── appinsights.bicep (Observability)
│   │   │   └── parameters/
│   │   │       ├── parameters.dev.json
│   │   │       ├── parameters.staging.json
│   │   │       └── parameters.prod.json
│   │   │
│   │   └── scripts/
│   │       ├── deploy-all.sh
│   │       ├── deploy-service.sh
│   │       ├── setup-keyvault.sh
│   │       └── init-vector-db.sql (SQL Server vector extension setup)
│   │
│   └── k8s/ (Optional, future)
│
├── docs/
│   ├── ARCHITECTURE.md (Layered design, microservices, async flow)
│   ├── AI-ML-INFRASTRUCTURE.md (10 requirements detailed)
│   ├── DESIGN-PATTERNS.md (Factory, Strategy, Repository with examples)
│   ├── API-CONTRACT.md (OpenAPI/Swagger per service)
│   ├── DATABASE-SCHEMA.md (ER diagram + AI/ML tables)
│   ├── MICROSERVICES.md (Service boundaries)
│   ├── EVENT-FLOWS.md (Async choreography)
│   ├── AI-ORCHESTRATION.md (How to use AIOrchestrator, not OpenAI directly)
│   ├── PROMPT-VERSIONING.md (Prompt management workflow)
│   ├── RULE-ENGINE.md (Rule definition, evaluation, examples)
│   ├── SIMILARITY-ENGINE.md (Tender comparison algorithm)
│   ├── OBSERVABILITY.md (Logging, tracing, metrics)
│   ├── FEATURE-TOGGLES.md (Toggle strategy, rollout plans)
│   ├── DEPLOYMENT.md (Azure deployment guide)
│   ├── RBAC-MODEL.md (Role & permission definitions)
│   ├── FRONTEND-DESIGN-SYSTEM.md (Dark theme, components, animations)
│   ├── DEVELOPMENT-SETUP.md (Local dev environment)
│   ├── PHASE-2-LOTAM.md (LOTAM architecture, Abstract Factory)
│   └── WHAT-NOT-TO-BUILD.md (Microservices overload, Event Sourcing, CQRS, Kubernetes, etc.)
│
├── .github/
│   ├── workflows/
│   │   ├── build-backend.yml
│   │   ├── build-frontend.yml
│   │   ├── build-and-push-docker.yml
│   │   ├── deploy-to-azure.yml
│   │   ├── run-tests.yml
│   │   ├── security-scan.yml (SAST, dependency check, PII scan)
│   │   └── performance-test.yml
│   ├── prompts/
│   │   └── plan-tabms.prompt.md (This plan)
│   └── CODEOWNERS
│
├── docker-compose.yml
├── .gitignore
├── .dockerignore
├── README.md
└── LICENSE
```

---

## AI/ML Database Entities (New + Enhanced)

| Component | Tables | Purpose |
|-----------|--------|---------|
| **AI Orchestration** | PromptTemplate, PromptVersion, PromptEvaluation, PromptModelMetadata, TokenUsageLog | Prompt versioning, cost tracking, model metadata, token budgets |
| **Document Intelligence** | DocumentMetadata, ClauseEmbedding, KeywordIndex, SemanticIndex, DocumentSection | Structured document parsing, semantic search prep, NLP analysis |
| **Vector Storage** | ClauseVectorIndex (embedding_id, clause_id, vector_array, model, distance_index) | Semantic similarity queries |
| **Rule Engine** | RuleDefinition, RuleContext, RuleAuditLog, RuleEvaluationResult | Configurable business rules (risk, bid, eligibility); audit trail |
| **Background Jobs** | JobScheduleLog, JobRetryLog, JobStatusUpdate, JobResult | Hangfire/Service Bus job tracking, status progression |
| **Observability** | AIDecisionLog, RiskScoringExplanation, ModelConfidenceScore, UserActionAudit | Decision transparency, audit trail, compliance |
| **Feature Flags** | FeatureFlag, FeatureFlagAudit, FeatureFlagUserSegment | Safe feature rollout, A/B testing, gradual deployment |
| **Similarity Engine** | TenderSimilarityIndex, SimilarityPairCache, HistoricalMarginsCorrelation, SimilarityExplanation | Tender comparison, margin prediction with confidence |

---

## Phase 1 Implementation Roadmap (6-9 months, 3-4 teams)

### Sprint 1-2: Foundation + AI/ML Infrastructure (Weeks 1-2)
Teams: 1-2 people (DevOps/Arch lead + 1 Backend lead)
- [ ] Initialize monorepo with layered service template
- [ ] Create Backend.sln with all 17 services/libraries
- [ ] Set up Angular 18 frontend with dark theme system
- [ ] Create all shared libraries (Shared, AIOrchestration, AIService, Infrastructure, DomainEvents, Extensions)
- [ ] Configure docker-compose (SQL Server, Redis, Hangfire, PostgreSQL for job DB)
- [ ] **CRITICAL:** Implement AIOrchestrator (never call OpenAI directly)
- [ ] **CRITICAL:** Set up Hangfire for background jobs (local dev)
- [ ] Set up Azure Resource Group, Key Vault, dependencies
- [ ] Create bicep templates for ContainerApps deployment
- [ ] Establish GitHub Actions CI/CD pipelines
- [ ] Document AI/ML architecture & guardrails ("Don't call OpenAI from controllers")

### Sprint 3-4: AI/ML Infrastructure Core Services (Weeks 3-4)
Teams: 1-2 people (Backend: Infrastructure + AI focus)
- [ ] **Implement Prompt Versioning** → Store prompt templates + versions in DB; create version management service
- [ ] **Implement AI Security Layer** → Prompt injection guard, PII detector, response validator in AIOrchestrator
- [ ] **Implement Token Tracking** → Log tokens used per tenant, per feature; set quota alerts
- [ ] **Implement Rule Engine** → RuleDefinition table, RuleEvaluator service, condition parser
- [ ] **Implement Vector Store** → SQL Server vector extension setup, clause embedding storage, similarity queries
- [ ] **Implement Similarity Engine (Light)** → TF-IDF keyword similarity, clause overlap calculator, cache layer
- [ ] **Implement Observability** → AIDecisionLog table, decision logger, confidence score tracker
- [ ] **Implement Feature Flags** → FeatureFlag table, feature manager service, rollout strategy config
- [ ] **Implement Job Status Tracking** → JobScheduleLog, JobStatusService, SignalR Hub for real-time UI updates
- [ ] TABMS.AuthService (JWT + multi-tenant RBAC)
- [ ] TABMS.AuditService (Event sourcing for audit logs)
- [ ] Set up Azure Service Bus for cloud job processing
- [ ] Create shared DomainEvents contracts

### Sprint 5-7: Document Service + Background Jobs Integration (Weeks 5-7)
Teams: 2 people (parallel)

**Team A - Document Processing (with Async):**
- [ ] Implement TABMS.DocumentService (Presentation/Application/Domain/Data layers)
  - Presentation: Upload controller, DTOs
  - Application: DocumentAnalysisService (uses AIOrchestrator, not OpenAI directly)
  - Domain: Tender, Document, Clause entities; ClauseClassifier service
  - Data: DocumentRepository, DocumentDbContext
  - File upload → Trigger ParseDocumentJob (async)
  - OCR (strategy: Tesseract or Azure AI)
  - AI clause extraction (via AIOrchestrator) → Extract + classify + store embeddings
  - Generate structured tender summary
  - Store clause embeddings → Enable future semantic search
  - Publish `DocumentParsed` domain event

**Team B - Background Job + Scope Analysis (with Async):**
- [ ] Implement TABMS.BackgroundJobService
  - Job types: ParseDocumentJob, ExtractClausesJob, ScoreTendersJob, GenerateSimilarityJob
  - Hangfire scheduler + status tracker
  - SignalR Hub for real-time job progress to UI
- [ ] Implement TABMS.ScopeAnalysisService (Presentation/Application/Domain/Data)
  - Extract technical specs, mandatory vs optional
  - Scope breakdown (Supply, Installation, T&C, Training, Docs)
  - Generate scope matrix, inclusion/exclusion list
  - Listen to `DocumentParsed` event → Trigger ExtractClausesJob

### Sprint 8-10: Compliance + Risk Services with Rule Engine (Weeks 8-10)
Teams: 2 people (parallel)

**Team A - Compliance (with Rule Engine + Strategy pattern):**
- [ ] Implement TABMS.ComplianceService (Presentation/Application/Domain/Data)
  - Application layer includes IComplianceStrategy (abstract) with GenericComplianceStrategy
  - Compare specs vs company standards
  - Auto-detect deviations (over/under specification)
  - Use Rule Engine to score deviations
  - Generate compliance matrix
  - Calculate cost impact per deviation
  - Publish `DeviationsIdentified` event

**Team B - Risk Assessment (with Rule Engine + Strategy pattern):**
- [ ] Implement TABMS.RiskAssessmentService (Presentation/Application/Domain/Data)
  - Application layer includes IRiskScoringStrategy (sets foundation for Phase 2 LOTAM)
  - Risk categories (Technical, Commercial, Legal, Schedule, Supply chain, Currency, Political)
  - Use Rule Engine to apply risk scoring rules
  - AI-powered mitigation suggestions (via AIOrchestrator)
  - Log decision with explanation (for observability)
  - Publish `RiskAssessmentComplete` event

- [ ] Implement TABMS.TimelineService (Presentation/Application/Domain/Data)
  - Deadline capture, LD clause analysis, critical path analysis
  - Reminder notifications

### Sprint 11-13: Cost, Similarity & Other Services (Weeks 11-13)
Teams: 2 people (parallel)

**Team A - Cost + Similarity:**
- [ ] Implement TABMS.CostEstimationService (strategy pattern for pricing)
  - BOM management, cost inputs
  - Margin calculator, scenario simulation
  - Risk-adjusted pricing, escalation factors
  - Publish `CostEstimationComplete` event

- [ ] Implement TABMS.SimilarityEngineService  ← NEW (Day-1 Lite)
  - TF-IDF keyword similarity calculator
  - Clause type overlap scorer
  - Spec overlap scorer
  - Historical margin correlation analyzer
  - Pre-compute similarity scores (batch job nightly)
  - Cache frequently compared tenders
  - Output: "This RFQ is 87% similar to Tender-2024-0156; historical margin: 18% ± 2%"

**Team B - Standards + Timeline:**
- [ ] Implement TABMS.StandardsLibraryService
  - IEC/ISO/ASTM/IEEE standards database
  - Clause-to-standard mapping
  - Non-standard requirement detection

- [ ] Implement TABMS.TimelineService (continued from Sprint 8-10)

### Sprint 14-15: Decision Engine + Reporting (Weeks 14-15)
Teams: 2 people (parallel)

**Team A - Bid Decision Engine:**
- [ ] Implement TABMS.BidDecisionService (strategy pattern for bid scoring)
  - Presentation/Application/Domain/Data layers
  - Application layer includes IBidScoringStrategy (extensible for Phase 2 AI-enhanced)
  - Scoring inputs: Margin, Risk, Strategic importance, Resource load, Competition, Client relationship
  - Use Rule Engine for bid logic
  - Win probability calculation
  - Bid recommendation (Bid / Conditional / No bid) + confidence score
  - Final approval workflow
  - Log decision with explanation
  - Publish `BidDecisionMade` event

**Team B - Reporting + Intelligence:**
- [ ] Implement TABMS.DashboardService (Presentation/Application/Domain/Data)
  - KPI aggregation (Active tenders, Risk score, Margin, Deviation count, Win probability, Approval status, Revenue forecast)
  - Executive report generation (PDF export with dark-theme styling)
  - Read-only aggregated query service
  - Show similarity insights ("Similar tenders won with higher margin")

- [ ] Implement TABMS.IntelligenceService (Presentation/Application/Domain/Data)
  - Historical tender storage & search
  - Similar tender comparison (leverage SimilarityEngine)
  - Win/loss analytics
  - Deviation trends
  - Margin analytics
  - **Exclusive:** Historical margin prediction (based on similar past tenders)

### Sprint 16-18: Frontend Development (Weeks 16-18)
Team: 1 person (Frontend lead)

**Angular 18 with Dark Theme + Micro-Animations:**
- [ ] Setup core module: Auth guards, JWT interceptor, error handling, role-based route protection
- [ ] Implement premium dark-theme design system (SCSS variables, component library, animation mixins)
- [ ] Implement layout shell & premium header (sidebar, user menu, breadcrumbs, real-time job indicator)
- [ ] **All 15 feature modules (lazy-loaded):**
  - **Document Upload:** Drag-drop file upload, OCR preview, clause visualization, async job tracking
  - **Tender Analysis:** Parsed tender summary, risk flags, clause browser, "Why?" explanation panel
  - **Scope Analysis:** Scope matrix table, inclusion/exclusion list, spec details (animated tables)
  - **Compliance:** Deviation matrix (interactive), cost impact per deviation, animated explanations
  - **Feasibility:** Feasibility tracker, SLD viewer, resource allocation, approval queue
  - **Cost Estimation:** BOM editor, cost breakdown, margin simulator, scenario comparison (animated charts)
  - **Risk Assessment:** Risk dashboard, mitigation actions, weighted scoring visualization (animated gauges), confidence indicator
  - **Timeline:** Gantt view, deadline tracker, LD clause alerts (animated timeline)
  - **Standards Library:** Search standards, clause mapping, audit (animated search results)
  - **Bid Decision:** Scoring summary, recommendation display, confidence score, approval workflow
  - **Dashboard:** KPI cards, revenue forecast, risk heatmap, tender status progress (animated KPI counters), similarity insights
  - **Intelligence:** Historical tender search, comparison, analytics charts, margin trends (animated time-series)
  - **Similar Tenders:** ← NEW: List of similar past tenders, margin ranges, vendor choices, outcome (won/lost)
  - **Admin:** User management, role assignment, system configuration, **rule engine UI**, audit logs, feature toggle management

### Sprint 19-20: Integration + Testing + Performance (Weeks 19-20)
Teams: All (1 per service + 1 frontend QA + 1 performance tester)
- [ ] End-to-end API integration testing (verify Factory/Strategy behavior, rule engine evaluation, similarity scoring)
- [ ] Frontend-backend API contract testing
- [ ] Deploy all services to Azure Container Apps
- [ ] Load & performance testing (dark theme rendering, micro-animation performance, vector similarity queries)
- [ ] Security audit (OWASP, auth, encryption, DI container, prompt injection, PII)
- [ ] AI accuracy testing (prompt evaluation, similarity scoring, risk scoring)
- [ ] UAT with stakeholders (dark theme feedback, animation smoothness, similarity accuracy)

---

## Phase 2: LOTAM Intelligence + Country-Agnostic Extensibility (Months 10-15)

**Timeline:** Parallel with Phase 1 tail-end stabilization

### LOTAM Integration

**Pre-Analysis Step:**
Users uploading tenders get optional LOTAM eligibility check:
1. Auto-parse tender → extract manufacturer requirements
2. Cross-check against Saudi Electricity Company LOTAM database
3. Identify eligible manufacturers + historical award trends
4. Display insights before full analysis

**Abstract Factory Pattern:**
```csharp
interface IAnalysisEngineFactory {
    IComplianceEngine CreateComplianceEngine(TenderMetadata tender);
    IRiskScoringEngine CreateRiskScoringEngine(TenderMetadata tender);
}

class GenericAnalysisEngineFactory : IAnalysisEngineFactory { ... }
class LOTAMAwareAnalysisEngineFactory : IAnalysisEngineFactory { ... }

// Startup: select based on config
var factory = config["AnalysisMode"] == "LOTAM" 
    ? new LOTAMAwareAnalysisEngineFactory() 
    : new GenericAnalysisEngineFactory();
```

### Phase 2 Enhancements

1. **TABMS.LOTAMIntelligenceService** (New microservice)
   - LOTAM database queries
   - Manufacturer eligibility matching
   - Historical award analytics

2. **Enhanced Services:**
   - **ComplianceService:** Add `LOTAMComplianceStrategy`
   - **RiskAssessmentService:** Add `LOTAMRiskScoringStrategy` (vendor reliability weighing)
   - **DashboardService:** LOTAM KPI cards ("Eligible Vendors", "Similar Wins")
   - **Frontend:** New `lotam-intelligence` lazy-loaded module

3. **UI Enhancements:**
   - LOTAM eligibility badge (animated pulse)
   - "Eligible Vendors" recommendations with win history
   - Historical award trend charts (animated)
   - Smooth transition between generic & LOTAM analysis modes

---

## Database Additions (Summary)

**Core Tables:**
- PromptTemplate, PromptVersion, PromptEvaluation, PromptModelMetadata
- DocumentMetadata, ClauseEmbedding, KeywordIndex, SemanticIndex
- ClauseVectorIndex
- RuleDefinition, RuleContext, RuleAuditLog, RuleEvaluationResult
- JobScheduleLog, JobRetryLog, JobStatusUpdate, JobResult
- AIDecisionLog, RiskScoringExplanation, ModelConfidenceScore, UserActionAudit
- FeatureFlag, FeatureFlagAudit, FeatureFlagUserSegment
- TenderSimilarityIndex, SimilarityPairCache, HistoricalMarginsCorrelation, SimilarityExplanation
- TokenUsageLog (per tenant, per feature)

---

## Decisions Made

- ✅ **Layered Modular Architecture:** Presentation/Application/Domain/Data per service
- ✅ **Factory Pattern:** Context-specific service instantiation
- ✅ **Strategy Pattern:** Interchangeable generic/country-specific behaviors
- ✅ **Repository Pattern:** SQL Server abstraction & testability
- ✅ **AI Orchestration Layer:** Central hub for all AI calls; NO direct OpenAI calls from controllers
- ✅ **Async Processing:** Hangfire (local) + Service Bus (cloud) for heavy operations from day-1
- ✅ **Prompt Versioning:** Competitive advantage; track accuracy, enable A/B testing, avoid prompt loss
- ✅ **Document Intelligence:** Structured metadata + embeddings enable semantic search + future RAG
- ✅ **Vector Database:** SQL Server vector extension for scalable similarity queries
- ✅ **Configurable Rule Engine:** Business rules in DB, not code; enables country-specific logic without redeployment
- ✅ **Observability & Audit:** Decision logs, confidence scores, user actions; builds enterprise trust
- ✅ **Feature Toggles:** Safe rollout of LOTAM, competitor pricing, negotiation AI without redeployment
- ✅ **Knowledge Graph Mindset:** DB relationships designed for future predictive analytics
- ✅ **AI Security:** Prompt injection guards, PII detection, response validation, output filtering from day-1
- ✅ **Tender Similarity Engine:** Day-1 lightweight (keyword + clause overlap); Phase 2 semantic enhancement
- ✅ **Dark Theme Frontend:** Premium enterprise design + micro-animations (fade-in stagger 150ms, slide-up 250ms, pulse alerts, hover transitions)
- ✅ **Abstract Factory (Phase 2):** Country-agnostic design; enables Saudi-specific logic without core changes
- ✅ **Monorepo:** All 17 services/libraries + frontend in one repo
- ✅ **Multi-Tenant RLS:** Row-level security in Azure SQL; AuthService manages tenant context

---

## What NOT to Add Day-1 (Avoid Overengineering)

❌ **Microservices for everything** — You have 13 domain + 2 infrastructure + 2 new AI = 17; that's enough
❌ **Event Sourcing** — Standard audit logging sufficient; don't store every state change
❌ **Complex plugin framework** — Rule engine covers customization; avoid overabstraction
❌ **Kubernetes** — Azure Container Apps handles orchestration; adds complexity with no benefit now
❌ **CQRS** — Event-driven communication covers async needs; CQRS adds ceremony
❌ **Data mesh** — One SQL Server per microservice is sufficient; don't federate data until needed
❌ **Full ML pipeline** — Start with rule engine + similarity scores; advance to ML models in Phase 3
❌ **GraphQL** — REST + domain events sufficient; GraphQL adds complexity for query optimization gains
❌ **Multiple vector stores** — Start with SQL Server vector extension; migrate if scaling beyond 10M embeddings
❌ **Real-time collaboration** — Not needed for day-1; add later if required

---

## Next Steps (To Execute)

1. **Week 1:** Create layered service template + Backend.sln with all 17 services/libraries
2. **Week 1:** Initialize Angular 18 with dark theme design system
3. **Week 1-2:** Implement AIOrchestrator (before any other AI work begins)
4. **Week 1-2:** Set up Hangfire + Job Status Tracking
5. **Week 2:** Establish database schema for AI/ML infrastructure
6. **Week 2:** Document guardrails ("Don't call OpenAI from controllers")
7. **Week 3:** Begin parallel development (Document Service + RuleEngine + SimilarityEngine + Auth)
8. **Week 5:** Release initial build (Document upload + parsing + async jobs working end-to-end)
9. **Months 2-3:** Complete remaining domain services
10. **Month 3:** Deploy to staging; collect feedback
11. **Month 4:** Polish, optimize, security audit
12. **Month 4.5:** Production launch
13. **Month 5+:** Begin Phase 2 (LOTAM intelligence, feature flag rollouts)

---

## Success Metrics (Phase 1)

- ✅ PDF parsing < 60 sec end-to-end (including async job)
- ✅ Clause extraction accuracy ≥ 85%
- ✅ Tender similarity accuracy ≥ 87%
- ✅ Risk scoring explanation visible in every decision
- ✅ Feature toggles enable rollout to 10% users in 1 click
- ✅ Zero AI calls from controllers (all via AIOrchestrator)
- ✅ Token usage tracked per tenant (cost transparency)
- ✅ Dark theme loads < 3 sec (including micro-animations)
- ✅ Similarity recommendations improve margin prediction by ≥ 10%
- ✅ System processes 1000+ tenders/day without downtime
