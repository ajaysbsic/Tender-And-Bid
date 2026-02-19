# TABMS - Tender Analysis & Bid Management System

**Phase 1: Modular Monolith (MVP, 3-4 months)**

A pragmatic, AI-driven tender analysis and bid management system built with **.NET 8** (modular monolith) and **Angular 18** (dark theme SPA). Moves fast, learns domain, scales strategically in Phase 2+.

## 🚀 Quick Start

### Prerequisites
- Docker & Docker Compose
- .NET 8 SDK (for local development without Docker)
- Node.js 20+ (for local Angular development)
- SQL Server 2022+ or LocalDB

### Start Development Environment
```bash
# Clone the repository
git clone <repo-url>
cd Tender-Bid-Management-System

# Start all containers (API, Frontend, Database, Cache, Async Jobs)
docker-compose up -d

# Access applications:
# Frontend: http://localhost
# API: http://localhost:8080
# Swagger: http://localhost:8080/swagger
# Hangfire Dashboard: http://localhost:8080/hangfire
```

### Local Development (No Docker)

#### Backend (.NET 8 API)
```bash
cd backend/TABMS.API

# Restore dependencies
dotnet restore

# Create & migrate database
dotnet ef database update

# Run API
dotnet run

# Run tests
dotnet test
```

#### Frontend (Angular 18)
```bash
cd frontend

# Install dependencies
npm install

# Start dev server (http://localhost:4200)
npm start

# Build for production
npm run build:prod

# Run tests
npm test
```

## 📋 Architecture

### Modular Monolith Design
- **Single .NET 8 API** with 13 domain modules + 4 AI/ML core services
- **Angular 18 SPA** with 14 lazy-loaded feature modules (dark theme)
- **Multi-tenant Azure SQL** (row-level security, ACID transactions)
- **Containerized** on Azure Container Apps (Phase 1)
- **Async Processing** via Hangfire (local) + Service Bus (cloud)
- **Real-time** updates via SignalR

### Domain Modules
1. **DocumentIntelligence** - OCR, parsing, metadata extraction
2. **TenderAnalysis** - Scope analysis, requirements matching
3. **ComplianceEngine** - Deviation detection, rule-driven evaluation
4. **FeasibilityTracker** - Technical assessment, feasibility scoring
5. **CostEstimation** - BOM, pricing strategies, scenarios
6. **RiskEngine** - Risk scoring, mitigation actions
7. **DecisionEngine** - Bid/no-bid recommendations
8. **DashboardAnalytics** - KPIs, reports, trends
9. **Intelligence** (Historical) - Pattern analysis, similarity engine
10. **StandardsLibrary** - IEC/ISO standards database
11. **Timeline** - Deadline tracking, critical path
12. **Auth** - JWT, RBAC, multi-tenant isolation
13. **Audit** - Event logging, decision trail

### AI/ML Core Services
- **AIOrchestrator** - Central hub, never call OpenAI directly
- **RuleEngine** - Database-driven business logic (LOTAM-ready)
- **SimilarityEngine** - Tender comparison (TF-IDF + embeddings)
- **BackgroundJobProcessor** - Async workflows
- **ObservabilityService** - Decision logs, confidence tracking
- **FeatureToggleService** - Safe rollout of new features

## 📊 Database

**Single Azure SQL Server** with:
- Multi-tenant isolation (row-level security)
- Vector extension for embeddings
- Full ACID transactions within modules
- Migration-based schema management (EF Core)

See [DATABASE-SCHEMA.md](docs/DATABASE-SCHEMA.md) for full entity diagram.

## 🔐 Security

- **JWT Authentication** with multi-tenant claim
- **RBAC** (Role-Based Access Control)
- **PII Detection** (e-mail, phone, SSN, etc.)
- **Prompt Injection Guards** (AI security)
- **Audit Logging** (every decision tracked)
- **Row-Level Security** in SQL Server

## 🧠 AI/ML Infrastructure

✅ **Keep ALL 10 critical requirements + bonus:**
1. AI Orchestration Service (no direct OpenAI calls)
2. Async Processing (Hangfire locally, Service Bus in production)
3. Prompt Versioning (A/B testing, rollback)
4. Document Intelligence (structured metadata, embeddings)
5. Vector Database (SQL Server vector extension)
6. Configurable Rule Engine (DB-driven, no hardcoding)
7. Observability & Audit (decision logs, confidence scores)
8. Feature Toggles (safe rollout)
9. Knowledge Graph Mindset (relationships for future ML)
10. AI Security (injection guards, PII detection, validation)
⭐ **Bonus:** Tender Similarity Engine (87%+ accuracy)

See [AI-ML-INFRASTRUCTURE.md](docs/AI-ML-INFRASTRUCTURE.md) for 10 core requirements.

## 🧪 Testing

- **Unit Tests** (TABMS.Unit.Tests)
- **Integration Tests** (TABMS.Integration.Tests)
- **E2E Tests** (TABMS.E2E.Tests)

```bash
# Run all tests
dotnet test backend/tests/

# Run with coverage
dotnet test /p:CollectCoverage=true
```

## 🌳 Phase 1 Roadmap (3-4 months)

### Sprint 1-2: Foundation (Weeks 1-2)
- [ ] Initialize monorepo & project structure
- [ ] Docker & local dev environment
- [ ] Azure infrastructure (Key Vault, SQL, Container Apps)
- [ ] CI/CD pipelines (GitHub Actions)

### Sprint 3-5: AI/ML Core + Auth (Weeks 3-5)
- [ ] AIOrchestrationService
- [ ] PromptVersioning & Management
- [ ] RuleEngine (DB-driven)
- [ ] SimilarityEngine
- [ ] BackgroundJobProcessor
- [ ] AuthService (JWT + RBAC)
- [ ] AuditService
- [ ] FeatureToggleService

### Sprint 6-9: Domain Modules (Weeks 6-9)
- [ ] DocumentIntelligence
- [ ] TenderAnalysis
- [ ] ComplianceEngine
- [ ] RiskEngine
- [ ] CostEstimation
- [ ] FeasibilityTracker
- [ ] DecisionEngine
- [ ] DashboardAnalytics
- [ ] IntelligenceModule
- [ ] StandardsLibrary
- [ ] TimelineModule

### Sprint 10-11: Frontend (Weeks 10-11)
- [ ] 14 lazy-loaded Angular modules
- [ ] Dark theme design system
- [ ] Real-time job status (SignalR)
- [ ] Admin panel (rules, toggles, audit)

### Sprint 12: Integration + Testing (Week 12)
- [ ] E2E testing & UAT
- [ ] Load testing
- [ ] Security audit
- [ ] Deploy to Azure Container Apps

## 🔄 Phase 2: Microservices Extraction (ONLY when needed)

Extract to microservices ONLY when specific triggers hit:

| Trigger | Extract | Why |
|---------|---------|-----|
| Doc parsing CPU >80% | DocumentIntelligenceService | Large PDFs, OCR bottleneck |
| AI processing queue >1000 | AIOrchestrationService | GPT-4 latency, rate limiting |
| Analytics queries slow | IntelligenceService | Historical data queries |
| LOTAM data scales 10x | LOTAMIntelligenceService | Multi-tenant isolation |
| Team grows to 6+ | Risk/Cost/Decision Services | Independent team ownership |

**Your modular monolith code makes extraction trivial** (vs. spaghetti code nightmare).

See [PHASE-2-EXTRACTION.md](docs/PHASE-2-EXTRACTION.md) for detailed extraction plan.

## 📚 Documentation

- [ARCHITECTURE.md](docs/ARCHITECTURE.md) - Full system design
- [MODULE-BOUNDARIES.md](docs/MODULE-BOUNDARIES.md) - Clear responsibilities
- [AI-ML-INFRASTRUCTURE.md](docs/AI-ML-INFRASTRUCTURE.md) - 10 core requirements
- [DATABASE-SCHEMA.md](docs/DATABASE-SCHEMA.md) - Entity diagram & DDL
- [API-CONTRACT.md](docs/API-CONTRACT.md) - REST endpoints
- [RULE-ENGINE.md](docs/RULE-ENGINE.md) - Configuration & usage
- [OBSERVABILITY.md](docs/OBSERVABILITY.md) - Logging, metrics, tracing
- [DEVELOPMENT-SETUP.md](docs/DEVELOPMENT-SETUP.md) - Local environment
- [PHASE-2-EXTRACTION.md](docs/PHASE-2-EXTRACTION.md) - When & how to extract services
- [FEATURE-TOGGLES.md](docs/FEATURE-TOGGLES.md) - Rollout strategies
- [SIMILARITY-ENGINE.md](docs/SIMILARITY-ENGINE.md) - Algorithm & caching

## 🚀 Deployment

### Development
```bash
docker-compose up -d
```

### Staging/Production (Azure Container Apps)
```bash
# Build & push images
docker build -t myregistry.azurecr.io/tabms-api:v1 ./backend/TABMS.API
docker build -t myregistry.azurecr.io/tabms-frontend:v1 ./frontend
docker push myregistry.azurecr.io/tabms-api:v1
docker push myregistry.azurecr.io/tabms-frontend:v1

# Deploy with Bicep
az bicep build infrastructure/azure/bicep/main.bicep
az deployment group create \
  -g RG-TABMS-PROD \
  -f infrastructure/azure/bicep/main.json \
  -p infrastructure/azure/bicep/parameters/production.json
```

See [infrastructure/azure/bicep/](infrastructure/azure/bicep/) for Bicep templates.

## 🤝 Contributing

1. Create a feature branch (`git checkout -b feature/YourFeature`)
2. Follow modular boundaries - own your module
3. Write unit + integration tests
4. Submit pull request with clear description

## 📞 Support

- **Documentation:** `/docs` folder
- **API Docs:** [http://localhost:8080/swagger](http://localhost:8080/swagger)
- **Hangfire Jobs:** [http://localhost:8080/hangfire](http://localhost:8080/hangfire)

## 📄 License

MIT License - See LICENSE file

---

**Built for learning and iteration. Phase 1 delivers MVP. Phase 2 scales pragmatically.**
