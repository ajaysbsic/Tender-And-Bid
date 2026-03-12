# API Contract (Current)

Base URL: `/api`

## Authentication
- `POST /auth/login`
- `POST /auth/register`
- `POST /auth/refresh`
- `POST /auth/logout`

## Admin (Role: Admin)
- `GET /admin/rules`
- `POST /admin/rules`
- `PATCH /admin/rules/{id}/toggle?isActive=true|false`
- `GET /admin/feature-flags`
- `POST /admin/feature-flags`
- `GET /admin/audit?take=100`
- `GET /admin/ai-decisions?take=100`

## Tender Lifecycle
- `GET /tenders`
- `GET /tenders/{id}`
- `POST /tenders`
- `PUT /tenders/{id}`
- `DELETE /tenders/{id}`
- `GET /tenders/{id}/progress`
- `POST /tenders/{id}/analyze`

### Create Tender Contract Notes
- `tenderDeadline` is now optional on `POST /tenders` intake payloads.
- If omitted, the backend sets a temporary placeholder deadline and continues analysis.
- AI extraction pipeline is expected to produce `ExtractedTenderDeadline` with `DeadlineExtractionStatus` (`Extracted` / `NotFound`) and confidence.

## Documents
- `POST /documents/upload` (multipart/form-data)
- `GET /documents/{id}`
- `GET /documents/tender/{tenderId}`
- `POST /documents/{id}/parse`

### Document Ingestion Notes
- Upload limit is configured for large tender files up to 1 GB.
- Parsing now uses chunked text windows for large extracted content.
- Parse artifacts are persisted in `DocumentMetadata` (chunk count, estimated page count, extraction lengths, truncation flag).

## Tender Analysis
- `POST /tenderanalysis/{tenderId}/run`
- `GET /tenderanalysis/{tenderId}`
- `GET /tenderanalysis/{tenderId}/summary` (returns detailed text and timestamp)
- `GET /tenderanalysis/{tenderId}/summary/download` (PDF file)

### Target Summary Schema (in progress)
- Mandatory categories: Purpose/Scope, Key Dates & Deadlines, Eligibility & Qualification, Technical/Commercial Requirements, Compliance/Legal Clauses, Risks & Red Flags.
- Dynamic categories may be included when detected by AI extraction.
- Structured output shape includes category list entries (`CategoryKey`, `CategoryTitle`, `Summary`, `Confidence`, `IsMandatoryCategory`).

## Documents
- `POST /documents/upload` (multipart/form-data)
- `GET /documents/{id}`
- `GET /documents/tender/{tenderId}`
- `POST /documents/{id}/parse`
- `POST /documents/{id}/summarize` (manually trigger summary generation)

## Compliance / Risk / Cost / Decision
- Compliance:
  - `POST /compliance/assess`
  - `GET /compliance/{tenderId}/latest`
- Risk:
  - `POST /risk/assess`
  - `GET /risk/{tenderId}/latest`
- Cost:
  - `POST /cost/estimate`
  - `GET /cost/{tenderId}/latest`
- Decision:
  - `POST /biddecision/make`
  - `POST /biddecision/auto/{tenderId}`
  - `GET /biddecision/{tenderId}/latest`

## Dashboard / Intelligence / Standards / Feasibility / Timeline / Audit
- Dashboard:
  - `GET /dashboard/summary`
  - `GET /dashboard/recent`
  - `GET /dashboard/pipeline`
- Intelligence:
  - `GET /intelligence/{tenderId}/similar`
  - `POST /intelligence/{tenderId}/refresh-similarity`
  - `GET /intelligence/{tenderId}/insights`
- Standards Library:
  - `GET /standardslibrary`
  - `GET /standardslibrary/{code}`
  - `POST /standardslibrary/search`
- Feasibility:
  - `POST /feasibility/assess`
  - `GET /feasibility/{tenderId}`
- Timeline:
  - `POST /timeline`
  - `GET /timeline/{id}`
  - `GET /timeline/tender/{tenderId}`
  - `PUT /timeline/{id}`
  - `DELETE /timeline/{id}`
- Audit:
  - `GET /audit`
  - `GET /audit/{id}`

## Realtime Contract
- SignalR hub: `/hubs/job-status`
- Messages:
  - `TenderStageUpdated` payload includes `tenderId`, `stage`, `status`, `message`, `progress`, `timestamp`
- Client method:
  - `SubscribeToTender(tenderId)`
