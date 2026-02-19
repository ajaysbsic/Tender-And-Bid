# Rule Engine

## Purpose
Centralize configurable business rules for compliance and future cross-module policies without hardcoding domain logic.

## Core Service
- `IRuleEngineService` / `RuleEngineService`
- Capabilities:
  - List rules by set
  - Upsert rule definitions
  - Toggle active/inactive state
  - Evaluate rule expression against context

## Data Model
- Table/entity: `RuleDefinitions`
- Key fields:
  - `RuleId`, `RuleSet`, `RuleExpression`
  - `Severity`, `Applicability`, `CostImpact`
  - `IsActive`, `Version`
  - Tenant + audit metadata

## API Surface
- Admin-only endpoints:
  - `GET /api/admin/rules`
  - `POST /api/admin/rules`
  - `PATCH /api/admin/rules/{id}/toggle`

## Evaluation Model (Current)
- Lightweight expression behavior in current implementation:
  - `true`/`false` literals
  - context key existence checks (`context.SomeKey`)
- Safe fallback: invalid expressions evaluate to `false`.

## Governance
- Upsert increments version and preserves audit trail via admin observability logs.
- Tenant-aware rule resolution.

## Next Enhancements
- Rich expression parser (boolean operators, numeric comparisons).
- Rule test harness and simulation endpoint.
- Version pinning per workflow run.
