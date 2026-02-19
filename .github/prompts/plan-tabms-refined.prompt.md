# TABMS: Tender Analysis & Bid Management System — Refined Implementation Plan
## Modular Monolith Architecture (Phase 1) → Microservices (Phase 2+)

**TL;DR**
Build a **modular monolith** (.NET 8 single deployable) organized into 11 domain modules (Document Intelligence, Tender Analysis, Compliance Engine, Feasibility Tracker, Cost Engine, Risk Engine, Decision Engine, Dashboard Analytics, Intelligence, Standards Library, Timeline) + Auth + Audit + 4 core AI/ML services (AIOrchestration, RuleEngine, SimilarityEngine, BackgroundJobProcessor) + Angular 18 dark-theme SPA. Deploy as containerized monolith on Azure Container Apps. **Keep all AI/ML sophistication** (orchestration, prompt versioning, vector embeddings, rule engine, observability, feature toggles, security) but eliminate microservices overhead. Phase 1 (3-4 months, 3 developers) delivers full MVP. Phase 2 extracts modules into microservices ONLY when specific scaling triggers hit (document processing, AI workloads, analytics, LOTAM scale). This is the **pragmatic architecture for learning** vs. premature **distributed complexity**.

---

## 🎯 Why Modular Monolith for Phase 1

### The Core Problem in Both Previous Plans

Both Plan-1 (13 microservices) and Plan-2 (still distributed-first) assume:
- ❌ You have scale from day-1
- ❌ Large DevOps-mature team
- ❌ Production traffic requires independent scaling
- ❌ Requirements are stable

**Your actual reality:**
- ✅ New product MVP stage
- ✅ AI/ML workflow experimentation
- ✅ Country logic (LOTAM, etc.) still forming
- ✅ Domain boundaries evolving
- ✅ Small team (3-4 developers)
- ✅ Iteration speed critical

**Verdict:** Microservices now = **architecture debt** + **delivery friction**

### Why Modular Monolith Wins Phase 1

| Factor | Monolith | Microservices |
|--------|----------|---------------|
| **Iteration Speed** | Local testing (1 command) | Distributed debugging (15+ containers) |
| **AI Experimentation** | Change prompt, redeploy 1 unit | Change prompt, coordinate 13 services |
| **Feature Development** | Add rule engine feature → single PR | Coordinate services → 3-4 PRs across repos |
| **Data Consistency** | Transactions within module → straightforward | Eventual consistency → orchestration nightmare |
| **Team Velocity** | 1 codebase + 1 release cycle | 13 codebases + 13 release cycles |
| **DevOps Overhead** | 1 container + 1 deployment | 13 containers + 13 deployments |
| **Debugging** | Stack trace → root cause | Logs scattered across 13 services |
| **Onboarding** | New dev: clone 1 repo, build locally | New dev: understand 13 services, local orchestration |
| **Production Support** | One binary to monitor | Alert fatigue across 13 services |

### Why Modular (Not Monolithic)

**Modular** means:
- Clear domain boundaries inside codebase (not distributed)
- Each domain has own controllers/services/repositories (no shared state)
- Domains communicate via internal interfaces (not HTTP)
- Can extract to microservices later with minimal changes
- Enables team to own domains independently (Team A: docs; Team B: risk; Team C: AI)

---

## 🏗️ Phase 1 Architecture: Modular Monolith

```
┌─────────────────────────────────────────────────────────────┐
│                    Angular 18 SPA (Dark)                     │
│                    Lazy-loaded 14 modules                    │
└──────────────────────────┬──────────────────────────────────┘
                           │
                           ↓
┌─────────────────────────────────────────────────────────────┐
│                TABMS.API (.NET 8 Monolith)                   │
│              Single containerized binary                     │
│                                                               │
│  ┌─────────────────────────────────────────────────────────┐ │
│  │ Presentation Layer (Controllers, DTOs)                  │ │
│  │ - DocumentController, TenderController, RiskController │ │
│  │ - SignalR Hubs for real-time job status                │ │
│  └─────────────────────────────────────────────────────────┘ │
│                           ↓                                  │
│  ┌─────────────────────────────────────────────────────────┐ │
│  │ DOMAIN MODULES (Interior Monolith Structure)            │ │
│  │                                                          │ │
│  │ • DocumentIntelligenceModule                            │ │
│  │ • TenderAnalysisModule                                  │ │
│  │ • ComplianceEngineModule (IComplianceStrategy)          │ │
│  │ • FeasibilityTrackerModule                              │ │
│  │ • CostEstimationModule (IPricingStrategy)               │ │
│  │ • RiskEngineModule (IRiskScoringStrategy)               │ │
│  │ • DecisionEngineModule (IBidScoringStrategy)            │ │
│  │ • DashboardAnalyticsModule                              │ │
│  │ • IntelligenceModule                                    │ │
│  │ • StandardsLibraryModule                                │ │
│  │ • TimelineModule                                        │ │
│  │ • AuthModule (JWT, RBAC, Multi-tenant)                 │ │
│  │ • AuditModule (Event logging)                           │ │
│  │                                                          │ │
│  └─────────────────────────────────────────────────────────┘ │
│                           ↓                                  │
│  ┌─────────────────────────────────────────────────────────┐ │
│  │ AI/ML Core Services (Shared, NOT separated)             │ │
│  │                                                          │ │
│  │ • AIOrchestrationService (Central hub, no direct OpenAI)│ │
│  │ • RuleEngineService (Configurable business logic)      │ │
│  │ • SimilarityEngineService (Tender comparison)           │ │
│  │ • BackgroundJobProcessor (Hangfire/Service Bus)         │ │
│  │ • ObservabilityService (Logging, audit, decision logs)  │ │
│  │ • FeatureToggleService (Safe rollout)                   │ │
│  │                                                          │ │
│  └─────────────────────────────────────────────────────────┘ │
│                           ↓                                  │
│  ┌─────────────────────────────────────────────────────────┐ │
│  │ Data Access Layer (EF Core + Repositories)              │ │
│  │ All queries through repositories (no scattered queries) │ │
│  └─────────────────────────────────────────────────────────┘ │
│                           ↓                                  │
│  ┌─────────────────────────────────────────────────────────┐ │
│  │ Domain Events (Internal Pub-Sub, not distributed)       │ │
│  │ - DocumentParsed → triggers ScopeAnalysis               │ │
│  │ - DeviationsFound → triggers RiskAssessment             │ │
│  │ - Async yet internal (no Service Bus yet)               │ │
│  └─────────────────────────────────────────────────────────┘ │
│                                                               │
└─────────────────────────────────────────────────────────────┘
                           ↓
┌─────────────────────────────────────────────────────────────┐
│              Azure SQL Server (Multi-Tenant)                │
│         Single database, row-level security, ACID           │
└─────────────────────────────────────────────────────────────┘
         ↓               ↓              ↓
    [Redis]     [Service Bus]    [Blob Storage]
   (Cache)      (Async Jobs)    (Documents)
```

---

## 📂 Project Structure

```
Tender-Bid-Management-System/
│
├── backend/
│   ├── TABMS.API/          ← Single .NET 8 API project (the monolith)
│   │   ├── src/
│   │   │   ├── Controllers/
│   │   │   │   ├── DocumentController.cs
│   │   │   │   ├── TenderController.cs
│   │   │   │   ├── RiskController.cs
│   │   │   │   ├── CostController.cs
│   │   │   │   ├── BidDecisionController.cs
│   │   │   │   ├── DashboardController.cs
│   │   │   │   └── AdminController.cs (rules, config, audit)
│   │   │   │
│   │   │   ├── Modules/
│   │   │   │   ├── DocumentIntelligence/
│   │   │   │   │   ├── Services/
│   │   │   │   │   ├── Factories/ (OCR strategy)
│   │   │   │   │   ├── Models/
│   │   │   │   │   ├── Repositories/
│   │   │   │   │   └── Events/
│   │   │   │   │
│   │   │   │   ├── TenderAnalysis/
│   │   │   │   ├── ComplianceEngine/ (IComplianceStrategy)
│   │   │   │   ├── FeasibilityTracker/
│   │   │   │   ├── CostEstimation/ (IPricingStrategy)
│   │   │   │   ├── RiskEngine/ (IRiskScoringStrategy)
│   │   │   │   ├── DecisionEngine/ (IBidScoringStrategy)
│   │   │   │   ├── DashboardAnalytics/
│   │   │   │   ├── Intelligence/
│   │   │   │   ├── StandardsLibrary/
│   │   │   │   ├── Timeline/
│   │   │   │   ├── Auth/ (JWT, RBAC, Multi-tenant)
│   │   │   │   └── Audit/ (Event sourcing)
│   │   │   │
│   │   │   ├── AI/ (AI/ML Core Services)
│   │   │   │   ├── AIOrchestration/
│   │   │   │   │   ├── IAIOrchestrator.cs
│   │   │   │   │   ├── PromptManagement/
│   │   │   │   │   ├── TokenTracking/
│   │   │   │   │   ├── Security/
│   │   │   │   │   └── Routing/
│   │   │   │   │
│   │   │   │   ├── RuleEngine/
│   │   │   │   ├── SimilarityEngine/
│   │   │   │   ├── BackgroundJobs/
│   │   │   │   ├── Observability/
│   │   │   │   ├── FeatureFlags/
│   │   │   │   ├── VectorStore/
│   │   │   │   └── SignalR/
│   │   │   │
│   │   │   ├── Shared/
│   │   │   │   ├── Models/
│   │   │   │   ├── Exceptions/
│   │   │   │   ├── Validators/
│   │   │   │   └── Middleware/
│   │   │   │
│   │   │   ├── Infrastructure/
│   │   │   │   ├── Persistence/
│   │   │   │   ├── Caching/
│   │   │   │   ├── Messaging/
│   │   │   │   └── External/
│   │   │   │
│   │   │   ├── DomainEvents/
│   │   │   │   ├── IDomainEvent.cs
│   │   │   │   ├── DomainEventPublisher.cs
│   │   │   │   └── Handlers/
│   │   │   │
│   │   │   └── Program.cs
│   │   │
│   │   ├── Dockerfile
│   │   ├── TABMS.API.csproj
│   │   └── appsettings.json
│   │
│   └── tests/
│       ├── TABMS.Unit.Tests/
│       ├── TABMS.Integration.Tests/
│       └── TABMS.E2E.Tests/
│
├── frontend/
│   ├── src/
│   │   ├── app/
│   │   │   ├── core/ (Auth, guards, interceptors)
│   │   │   ├── shared/ (Common components)
│   │   │   ├── modules/ (14 lazy-loaded features)
│   │   │   └── layout/
│   │   ├── styles/ (Dark theme SCSS)
│   │   └── assets/
│   │
│   ├── angular.json
│   ├── package.json
│   ├── Dockerfile
│   └── nginx.conf
│
├── infrastructure/
│   ├── docker/
│   │   ├── docker-compose.yml
│   │   └── scripts/
│   │
│   └── azure/
│       ├── bicep/
│       │   ├── main.bicep
│       │   ├── modules/
│       │   └── parameters/
│       │
│       └── scripts/
│
├── docs/
│   ├── ARCHITECTURE.md (Modular monolith design)
│   ├── MODULE-BOUNDARIES.md (Clear responsibilities)
│   ├── AI-ML-INFRASTRUCTURE.md (10 core requirements)
│   ├── DESIGN-PATTERNS.md (Factory, Strategy, Repository)
│   ├── DATABASE-SCHEMA.md (All tables in single DB)
│   ├── API-CONTRACT.md (Single API endpoints)
│   ├── RULE-ENGINE.md (Configuration & usage)
│   ├── SIMILARITY-ENGINE.md (Algorithm & caching)
│   ├── OBSERVABILITY.md (Logging, metrics, tracing)
│   ├── FEATURE-TOGGLES.md (Rollout strategies)
│   ├── PHASE-2-EXTRACTION.md (When & how to extract services)
│   ├── PHASE-2-LOTAM.md (Abstract Factory for country logic)
│   └── DEVELOPMENT-SETUP.md (Local environment guide)
│
├── .github/
│   ├── workflows/
│   │   ├── build-and-test.yml
│   │   ├── docker-push.yml
│   │   ├── deploy-to-staging.yml
│   │   ├── deploy-to-production.yml
│   │   ├── security-scan.yml
│   │   └── performance-test.yml
│   │
│   └── prompts/
│       └── plan-tabms-refined.prompt.md (This plan)
│
├── docker-compose.yml
├── .gitignore
├── README.md
└── LICENSE
```

---

## 🔴 AI/ML Infrastructure (Keep ALL from Plan-1)

All 10 critical requirements + bonus from Plan-1 are **kept intact**:

✅ **1. AI Orchestration Service** (Central hub, no direct OpenAI calls from controllers)
✅ **2. Async Processing + Background Jobs** (Hangfire local, Service Bus cloud)
✅ **3. Prompt Versioning** (Competitive advantage, A/B testing, rollback)
✅ **4. Document Intelligence** (Structured metadata, embeddings, semantic search prep)
✅ **5. Vector Database** (SQL Server vector extension for embeddings)
✅ **6. Configurable Rule Engine** (DB-driven business logic, no hardcoding)
✅ **7. Observability & Audit** (Decision logs, confidence scores, audit trail)
✅ **8. Feature Toggles** (Safe rollout of LOTAM, country rules, negotiation AI)
✅ **9. Knowledge Graph Mindset** (DB relationships for future predictive analytics)
✅ **10. AI Security** (Prompt injection guards, PII detection, validation, filtering)
⭐ **Bonus: Tender Similarity Engine** (Day-1 lightweight: keyword + clause overlap)

**All implemented in the monolith, not distributed yet. Extracted to services in Phase 2 when needed.**

---

## 📊 Database Strategy (Single, Multi-Tenant)

**One Azure SQL Server database** with:
- Row-Level Security (RLS) for multi-tenant isolation
- All modules' tables in single schema
- ACID transactions within modules (no eventual consistency pain)
- Extract data stores only when specific module scales (Phase 2+)

**Entities:**
- DocumentIntelligence: Tender, Document, Clause, DocumentMetadata, ClauseEmbedding
- ComplianceEngine: ComplianceMatrix, Deviation, DeviationCostImpact
- CostEstimation: BOM, CostSheet, MaterialCost, LaborCost, Escalation
- RiskEngine: RiskAssessment, RiskCategory, MitigationAction, RuleDefinition
- DecisionEngine: BidDecision, ScoringCriteria, WinProbability
- AI/ML: PromptTemplate, PromptVersion, AIDecisionLog, JobScheduleLog, FeatureFlag, etc.
- Core: User, Role, Permission, AuditLog, TokenUsageLog

---

## 🚀 Phase 1 Implementation Roadmap (3-4 months, 3 developers)

### Sprint 1-2: Foundation (Weeks 1-2)
**Team: 3 people**
- [ ] Initialize monorepo with modular structure
- [ ] Create TABMS.API project with all 13 module folders
- [ ] Set up Angular 18 with dark theme
- [ ] Create docker-compose (MSSQL, Redis, Hangfire, Service Bus emulator)
- [ ] Set up Azure infrastructure & Key Vault
- [ ] Create Bicep template for single Container App
- [ ] Establish GitHub Actions CI/CD (single build pipeline)
- [ ] **CRITICAL:** Implement AIOrchestrator (never call OpenAI from modules)
- [ ] **CRITICAL:** Implement Hangfire job scheduling
- [ ] Document module boundaries & architectural guardrails

### Sprint 3-5: AI/ML Core + Auth (Weeks 3-5)
**Team: 2 people**
- [ ] Implement AIOrchestrationService (prompt mgmt, token tracking, security, routing)
- [ ] Implement PromptVersioning (DB + management)
- [ ] Implement RuleEngine (DB-driven, audit trail)
- [ ] Implement SimilarityEngine (TF-IDF, embeddings, caching)
- [ ] Implement BackgroundJobProcessor (Hangfire setup)
- [ ] Implement FeatureToggleService (LaunchDarkly / FeatureManagement)
- [ ] Implement ObservabilityService (AI decision logs, confidence tracking)
- [ ] Implement AuthService (JWT + multi-tenant RBAC)
- [ ] Implement AuditService (event logging)
- [ ] Set up Vector Store (SQL Server vector extension)

### Sprint 6-9: Domain Modules (Weeks 6-9, parallel teams)
**Team: 2-3 people (parallel)**
- [ ] DocumentIntelligence Module (upload, OCR, AI extraction)
- [ ] TenderAnalysis Module (metadata & specs)
- [ ] ComplianceEngine Module (deviations, rule engine)
- [ ] RiskEngine Module (scoring, mitigation)
- [ ] CostEstimation Module (pricing, scenarios)
- [ ] FeasibilityTracker Module (technical assessment)
- [ ] DecisionEngine Module (bid/no-bid scoring)
- [ ] DashboardAnalytics Module (KPIs, reports)
- [ ] IntelligenceModule (historical analytics, similarity)
- [ ] StandardsLibrary Module (IEC/ISO database)
- [ ] TimelineModule (deadline tracking)

### Sprint 10-11: Frontend (Weeks 10-11)
**Team: 1 person**
- [ ] Auth guards, guards, interceptors
- [ ] Dark theme design system
- [ ] All 14 lazy-loaded feature modules
- [ ] Real-time job status (SignalR)
- [ ] Decision explanations ("Why?")
- [ ] Admin panel (rules, toggles, audit)

### Sprint 12: Integration + Testing (Weeks 12)
**Team: 3 people**
- [ ] End-to-end testing
- [ ] Load testing
- [ ] Security audit
- [ ] Deploy to Azure Container Apps
- [ ] UAT with stakeholders

---

## 🔄 Phase 2: Extract to Microservices (ONLY when needed)

**Extraction Triggers:**

| Trigger | Extract | Why |
|---------|---------|-----|
| Document parsing CPU >80% | DocumentIntelligenceService | Large PDFs, OCR bottleneck |
| AI processing queue >1000 | AIOrchestrationService | GPT-4 latency, rate limiting |
| Analytics queries slow | IntelligenceService | Historical data, complex aggregations |
| LOTAM data scales 10x | LOTAMIntelligenceService | Multi-tenant LOTAM isolation |
| Team grows to 6+ | Risk/Cost/Decision Services | Team ownership model |

**Extraction is trivial:** Your modular monolith code makes it a simple refactor (vs. spaghetti code extraction nightmare).

---

## 🎓 Key Insight

> "Your biggest risk is NOT scaling. Your biggest risk is rigidity + slow iteration + AI workflow complexity. So you need **flexibility > scalability**."

**Phase 1:** Monolith. Move fast. Learn domain.
**Phase 2:** Extract. Scale. Add LOTAM. Perfect country logic.
**Phase 3+:** Full microservices + ML pipeline + graph analytics.

This is the pragmatic path.

---

## 📋 Decisions Made

- ✅ **Modular Monolith (Phase 1):** Single deployable, clear module boundaries, rapid iteration
- ✅ **Extract to Microservices (Phase 2+):** Only when specific triggers hit
- ✅ **Factory Pattern:** OCR strategy, Pricing strategy, Risk scoring (LOTAM-ready)
- ✅ **Repository Pattern:** EF Core abstraction, testability
- ✅ **AI Orchestration:** Central hub, never direct OpenAI calls
- ✅ **Async Processing:** Hangfire (local) + Service Bus (cloud)
- ✅ **Prompt Versioning:** Competitive advantage, A/B testing
- ✅ **Rule Engine:** DB-driven, no hardcoding
- ✅ **Vector Embeddings:** Foundation for semantic search (Phase 2)
- ✅ **Observability:** Decision logs, confidence scores, audit trail
- ✅ **Feature Toggles:** Safe rollout
- ✅ **Similarity Engine:** Day-1 lightweight, Phase 2 semantic enhancement
- ✅ **Single Database:** Multi-tenant RLS, ACID transactions
- ✅ **Containerized:** Docker everywhere
- ✅ **Abstract Factory (Phase 2):** Country-agnostic design

---

## Success in Phase 1

- ✅ Full tender workflow end-to-end
- ✅ MVP delivered in 3-4 months (not 6-9)
- ✅ AI orchestration working
- ✅ Async processing functioning
- ✅ Similarity engine operational (87%+ accuracy)
- ✅ Feature toggles enabling safe rollout
- ✅ Dark theme loads < 3 sec
- ✅ Code structure enables Phase 2 extraction
- ✅ Small team velocity remains high
- ✅ Learn domain without architecture debt
