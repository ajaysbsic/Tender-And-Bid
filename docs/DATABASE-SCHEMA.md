# Database Schema (Phase 1)

## Database Strategy
- Engine: Azure SQL / SQL Server via EF Core.
- Shape: single database, tenant-aware entities.
- Isolation: tenant ID fields + tenant-aware repositories/query filters.
- Transaction model: ACID transactions inside monolith boundaries.

## Core Domain Tables (Implemented)
- Tender workflow:
  - `Tenders`
  - `Documents`
  - `Clauses`
  - `DocumentMetadata`
  - `TenderAnalyses` (now includes `DetailedSummary` and `SummaryGeneratedAt` for AI-generated long-form summaries)
- Compliance/Risk/Cost/Decision:
  - `ComplianceAssessments`
  - `Deviations`
  - `RiskAssessments`
  - `RiskFactors`
  - `MitigationActions`
  - `CostSheets`
  - `CostBreakdowns`
  - `BidDecisions`
  - `ScoringFactors`
- Intelligence/Timeline:
  - `TenderSimilarities`
  - `Timelines`

## Identity and Access Tables (Implemented)
- `Users`
- `Roles`
- `Permissions`
- `UserRoles`
- `RefreshTokens`

## AI/Control Plane Tables (Implemented)
- `PromptTemplates`
- `PromptVersions`
- `AIDecisionLogs`
- `RuleDefinitions`
- `FeatureFlags`
- `AuditLogs`

## Entity Notes
- Most entities derive from tenant/base entities and include:
  - `Id`, `TenantId`, timestamps, and soft-delete metadata.
- Similarity storage:
  - `TenderSimilarities` stores current/historical tender pair and similarity attributes.
- Prompting governance:
  - `PromptTemplates` + `PromptVersions` supports versioning and active prompt selection.

## Indexing and Constraints (Recommended)
- Composite indexes for tenant-aware reads:
  - `(TenantId, IsDeleted)` plus domain lookups.
- High-value indexes:
  - `RuleDefinitions(TenantId, RuleSet, RuleId)`
  - `FeatureFlags(TenantId, FeatureName)`
  - `TenderSimilarities(CurrentTenderId, SimilarityScore DESC)`
  - `AuditLogs(TenantId, CreatedAt DESC)`

## Phase 2 Considerations
- If extraction occurs, keep this DB as source-of-truth initially and introduce read models incrementally.
- Start with module-specific schemas before splitting physical databases.
