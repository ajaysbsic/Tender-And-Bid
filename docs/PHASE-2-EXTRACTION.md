# Phase 2 Extraction Plan (Modular Monolith -> Microservices)

## Principle
Extract only when measurable scale/team triggers are reached. Keep the monolith as the source-of-truth until extraction value exceeds operational cost.

## Candidate Extractions and Triggers
- Document Intelligence Service
  - Trigger: sustained CPU/latency pressure from OCR/parse workloads.
- AI Orchestration Service
  - Trigger: queue buildup, model rate-limit bottlenecks, high token traffic.
- Intelligence/Analytics Service
  - Trigger: heavy historical aggregation and long-running similarity queries.
- Decision/Risk/Cost Services
  - Trigger: independent team ownership and divergent release cadence.

## Extraction Readiness Checklist
- Stable API contract for module.
- Internal event contract documented and versioned.
- Data ownership boundaries clear.
- Observability and SLOs defined.
- Backfill/migration plan agreed.

## Recommended Extraction Sequence
1. Intelligence module (lowest transactional coupling).
2. Document Intelligence (compute-heavy and async-friendly).
3. AI Orchestration (traffic and policy centralization).
4. Remaining decision pipeline modules by organizational ownership.

## Migration Pattern
- Step 1: Keep API endpoint in monolith; proxy internally to extracted service.
- Step 2: Dual-write/dual-read where necessary with validation.
- Step 3: Shift event publisher/consumer to external bus.
- Step 4: Remove in-monolith implementation after soak period.

## Data Strategy During Extraction
- Start with shared database + schema separation.
- Move to service-owned databases once contracts stabilize.
- Introduce read models and async reconciliation for cross-service views.
