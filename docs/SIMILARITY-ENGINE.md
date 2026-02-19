# Similarity Engine

## Purpose
Find historical tenders similar to the current tender and provide actionable intelligence for pricing/decision support.

## Current Implementation
- Service: `IIntelligenceService` / `IntelligenceService`.
- Endpoints:
  - `GET /api/intelligence/{tenderId}/similar`
  - `POST /api/intelligence/{tenderId}/refresh-similarity`
  - `GET /api/intelligence/{tenderId}/insights`

## Algorithm (Phase 1)
Weighted score from three components:
- Text similarity (`0.7`): Jaccard similarity on tokenized fields (`projectName`, `description`, `industry`, `countryCode`).
- Budget similarity (`0.2`): relative distance between estimated budgets.
- Industry match (`0.1`): exact match bonus.

Final score is clamped to `[0,1]` and persisted.

## Data Persistence
- Table/entity: `TenderSimilarities`
- Stores:
  - current tender / historical tender IDs
  - similarity score
  - historical outcome, bid price, win probability snapshots

## Lifecycle
- Pull path: if no similarities exist, service performs refresh automatically.
- Push path: domain event chain refreshes similarity after bid decision completion.

## Performance Notes
- Candidate pool currently bounded (`Take(200)`) before ranking.
- Top-N output bounded (`1..20`).

## Phase 2 Enhancements
- Add embedding vectors and semantic retrieval.
- Introduce ANN/vector index support.
- Separate scoring profiles by market/region (LOTAM, etc.).
