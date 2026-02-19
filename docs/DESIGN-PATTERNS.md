# Design Patterns in TABMS

## Overview
TABMS Phase 1 follows a modular monolith pattern and applies targeted design patterns for extensibility, testability, and future extraction.

## 1) Modular Monolith (Structural Pattern)
- Implementation: single deployable API with feature modules under `backend/TABMS.API/src/Modules/*`.
- Benefit: fast iteration and coherent transactions while preserving clear module boundaries.
- Phase 2 readiness: modules can be extracted to microservices by replacing internal calls with contracts/events.

## 2) Repository Pattern
- Implementation: generic repository abstractions in infrastructure and tenant-aware repository usage in controllers/services.
- Benefit: keeps data access centralized and reduces query scattering.
- Example: `IRepository<T>` usage in `TendersController`, `DocumentsController`, and AI services.

## 3) Strategy Pattern
- Planned and partially modeled for domain variants:
  - Compliance strategy (`IComplianceStrategy`) for country-specific compliance behavior.
  - Pricing strategy (`IPricingStrategy`) for cost models.
  - Risk scoring strategy (`IRiskScoringStrategy`) for scoring variants.
- Benefit: country/industry logic can evolve without rewriting core workflows.

## 4) Factory/Abstract Factory (Phase 2-focused)
- OCR and country logic are intended to use Factory abstractions as region packs grow (e.g., LOTAM-specific packs).
- Benefit: runtime selection of handlers while keeping module APIs stable.

## 5) Orchestration Pattern (AI)
- `AIOrchestrationService` is the centralized AI entry point.
- Rules:
  - Modules should not call model providers directly.
  - Prompt/security/logging concerns are handled in orchestration layer.
- Benefit: consistent governance and observability for all AI operations.

## 6) Internal Event-Driven Pattern
- Domain events are published and handled internally (`DomainEvents` folder).
- Example chain:
  - Document parsed -> Tender analysis
  - Compliance deviations -> Risk assessment
  - Risk completed -> Cost estimation
  - Cost completed -> Bid decision
  - Bid decision -> Similarity refresh
- Benefit: loose coupling between modules without distributed system overhead.

## 7) Background Job Pattern
- Hangfire-backed jobs coordinate async pipeline stages.
- SignalR publishes stage updates to clients.
- Benefit: resilient long-running execution and real-time UX feedback.

## 8) Feature Toggle Pattern
- Feature flags stored in DB (`FeatureFlags`) and exposed via Admin APIs.
- Benefit: safe rollouts and controlled activation for high-risk functionality.

## 9) Observability/Audit Pattern
- `ObservabilityService` persists audit and AI decision records.
- Benefit: auditability, troubleshooting, and governance trail for both user and AI actions.
