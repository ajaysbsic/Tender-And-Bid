### 🔎 1. How the system “does tender analysis” today

The codebase is organised as a **modular monolith**.  A tender document flows through a small pipeline:

1. **Upload** – `DocumentsController.Upload` writes the file to `storage/…`, creates a `Document` row with `Status = "Uploaded"`.  
2. **Parse** – `DocumentsController.Parse` calls  
   `DocumentParsingService.ParseDocumentAsync`.  
   * This service reads bytes from disk (placeholder for blob storage), calls `ParseTransientDocumentAsync` which currently performs a simple regex‑based clause extraction and returns a `ParsedDocumentResult`.  
   * The result is saved (clauses → `Clause` table, `Document.ExtractedText`, status set to “Parsed”), and a `DocumentParsedEvent` is published.
3. **Analysis orchestration** – `AnalysisWorkflowService.RunFullAnalysisAsync` is the master orchestrator.  
   * It ensures documents are parsed, then calls `ITenderAnalysisService.AnalyzeDocumentAsync` (simple “scope summary” + fit score), and dispatches other module services (`ComplianceAssessmentService`, `RiskAssessmentService`, …).  
   * The workflow returns a `FullAnalysisRunResponse` with flags and scores.
4. **API surface**  
   * `TenderAnalysisController` exposes `POST /api/TenderAnalysis/{id}/run` and `GET /api/TenderAnalysis/{id}` (returns `TenderAnalysisDto` with `ScopeSummary` etc).  
   * `DocumentsController` handles upload/parse/list operations.  
   * `TendersController` handles tender CRUD and progress endpoints.

5. **Front‑end**  
   * `documents.component.ts` drives the upload/parse UI and shows `ParsedDocumentResult` (clause list, OCR flags).  
   * `workflow.component.ts` shows latest `TenderAnalysisDto` (scope summary, fit score) as part of the workflow snapshot.

---

### 🤖 AI orchestration & prompt handling

The project already includes a central AI service:

* **`IAIOrchestrator` / `AIOrchestrationService`** – every AI call must go through this.  
  * Features: prompt versioning (`PromptTemplate`/`PromptVersion`), security checks, feature‑flag gating, token counting, audit logs (`AIDecisionLog`).  
  * Current implementation is stubbed (returns `[AI:{UseCase}] {prompt}`) but shows where real OpenAI calls will occur.

* **Prompt model** – `PromptTemplate` and `PromptVersion` are tenant‑scoped.  Use‑cases are arbitrary strings (e.g. `TenderAnalysis`, `RiskScoring`).

* **Example use‑cases**  
  * `DocumentParsingService.ExtractClausesAsync` contains a comment “Uses AI orchestrator to identify contractual obligations via prompting”, but the code is currently regex.  
  * LOTAM analysis is entirely heuristic; no AI calls yet.

---

### 🗃️ Data models & DTOs

Relevant entities:

| Entity | Key fields | notes |
|--------|------------|-------|
| `Document` | `Id, TenderId, BlobPath, ExtractedText, Status` | built in `DocumentParsingService` |
| `Clause` | clause text/type/importance |
| `TenderAnalysis` | `TenderId, ScopeSummary, FitScore…` | **no long summary today** |
| `Tender` | core tender metadata |
| `PromptTemplate` / `PromptVersion` / `AIDecisionLog` | for prompt versioning and audit |

DTOs mirror entities; `TenderAnalysisDto` exposes `ScopeSummary`.  Workflow models (`workflow.models.ts`) contain the same fields.

---

### 📁 Key files & locations

| Area | Representative files |
|------|----------------------|
| **Document parsing** | `src/Modules/DocumentIntelligence/Services/DocumentParsingService.cs` |
| **Tender analysis** | `src/Modules/TenderAnalysis/Services/TenderAnalysisService.cs` |
| **Orchestration** | `src/Modules/TenderAnalysis/Services/AnalysisWorkflowService.cs` |
| **Controllers** | `Controllers/DocumentsController.cs`, `TenderAnalysisController.cs`, `TendersController.cs` |
| **AI orchestration** | `src/AI/AIOrchestration/AIOrchestrationService.cs` |
| **LOTAM logic** | `src/Modules/Intelligence/Services/LOTAMComparisonService.cs` |
| **Front‑end** | `frontend/src/app/modules/documents/documents.component.ts`, `workflow.component.ts` |
| **Models/DTOs** | `Shared/Models/CoreEntities.cs`, `Shared/DTOs/DtoModels.cs` and `frontend/src/app/core/models/workflow.models.ts` |
| **Database context** | `Infrastructure/Persistence/TabmsDbContext.cs` (entity configurations) |
| **Docs & plans** | `docs/MODULE-BOUNDARIES.md`, `docs/ARCHITECTURE.md`, `.github/prompts/plan-tabms-refined.prompt.md` |

---

### ✅ Existing “summary‑like” features to mimic

* **Scope summary** – very short snippet generated in `TenderAnalysisService.BuildScopeSummary`.
* **LOTAM extraction summaries** – `LotamComparisonResultDto` includes `TenderDocumentExtraction`/`LotamDocumentExtraction` (clause counts, OCR metadata).  The front‑end renders these in the LOTAM UI.
  
These patterns show:

* DTO → `xxxSummaryDto` with simple fields.
* Services performing synchronous analysis and returning DTOs.
* Controller methods that take files via `[FromForm]`.

---

### ⚠️ Gaps & considerations for the new feature

1. **No long‑form summary stored**  
   * `TenderAnalysis` has no field for a 2‑3 page narrative.  You’ll need to extend the model or add a separate `TenderSummary` (tenant‑scoped) table.  
   * Update EF Core migration accordingly.

2. **Trigger point**  
   * Requirement: “when a tender document is uploaded”. Current pipeline: upload → parse → analysis (optional).  
   * Decide whether summarization happens during parsing (DocumentParsingService) or as part of the analysis workflow.

3. **AI prompt & token limits**  
   * Tender documents may be large – the orchestrator must chunk input or summarise incrementally before calling the model.  
   * Choose model/`MaxTokens` carefully (GPT‑4‑o or 8k).  
   * Add logic to `AIRequest` for streaming or multi‑call if necessary.

4. **Downloadable result**  
   * Backend needs one or two new endpoints (GET summary, GET summary/download).  
   * Could simply return plain text and let front‑end convert to PDF, or generate PDF server‑side.

5. **DTO / front‑end changes**  
   * Add `TenderSummaryDto` (or extend `TenderAnalysisDto`) with `SummaryText`, `GeneratedAt`, maybe `DocumentId`.  
   * Update `workflow.models.ts` accordingly and create UI components/buttons.

6. **UI placement**  
   * Documents view might show “Summary produced” and a “Download” button.  
   * Workflow snapshot could show a truncated teaser.

7. **Observability & auditing**  
   * Use `AIOrchestrationService.ExecuteAsync` with a new use‑case, log decision.  
   * Add entries to prompt templates for this use‑case.

8. **Database schema & migrations**  
   * If you extend `TenderAnalysis` add new column(s) with appropriate length (e.g. `nvarchar(max)`) or choose separate table.  
   * Ensure row‑level security rules apply.

9. **Background jobs / concurrency**  
   * Generating the summary may take some time; consider enqueueing via Hangfire (see `IMPLEMENTATION-STATUS.md` examples) rather than locking the upload/parse call.  
   * Emit domain event (`DocumentParsedEvent` already triggers analysis; you could add another handler or reuse the existing workflow job).

10. **Multi‑tenant & feature flags**  
   * New prompt use‑case should respect the `AIOrchestration` feature flag.  
   * Possibly add a new feature flag (e.g. `SummaryGeneration`) for controlled rollout.

11. **Data retention / storage**  
   * Decide how long summaries are kept, or if regenerated each time.  
   * If storing PDFs/binary, consider implementing `IDocumentStorageService` (mentioned in implementation-status).

---

### 🛠︎ High‑level implementation plan

1. **Data layer**  
   * Add `SummaryText` (nvarchar(max)) to `TenderAnalysis` or create `TenderSummary` entity.  
   * Create/modify DTO (`TenderSummaryDto`), AutoMapper mapping.

2. **Service layer**  
   * Create `ITenderSummaryService` + `TenderSummaryService`  
     * Method `GenerateAsync(Guid documentId, CancellationToken)` – fetch document text, chunk if necessary, build a prompt describing the requirement (criteria, equipment, risks…), call `_aiOrchestrator.ExecuteAsync`.  
     * Store result and timestamp in DB.  
   * Enhance `AnalysisWorkflowService` or `DocumentParsedEvent` handler to call the new service.

3. **AI orchestration**  
   * Add a prompt template/use‑case (e.g. `TenderDocumentSummary`) in database seed or admin UI.  
   * Write prompt text describing the desired 2‑3 page structure.  
   * Handle token splitting (helper method).

4. **Controllers**  
   * `TenderAnalysisController` or new `SummaryController` with  
     * `GET /api/tenders/{tenderId}/summary`  
     * `GET /api/tenders/{tenderId}/summary/download` (returns PDF/text)  
     * Possibly `POST /api/documents/{id}/summarize` for manual trigger.

5. **Front‑end**  
   * Add new section to `documents.component.ts` or `workflow.component.ts` showing summary, “Generate/Regenerate” and “Download” buttons.  
   * Extend `WorkflowService` with new HTTP methods.  
   * Update models (`workflow.models.ts`) and add new components as needed.

6. **Background job & real‑time updates**  
   * If summarization is asynchronous, schedule a Hangfire job and broadcast status via SignalR (see `JobStatusService`).  
   * Update `JobTriggerResponse` if necessary.

7. **Testing**  
   * Unit tests for new service, controller and front‑end component.  
   * Integration/E2E tests to verify summary appears after upload and download works.

8. **Documentation**  
   * Update `docs/MODULE-BOUNDARIES.md` under TenderAnalysis to describe new outputs.  
   * Add notes to `docs/AI-ML-INFRASTRUCTURE.md` about prompt usage, token handling.  
   * Possibly add sample prompts under `.github/prompts`.

---

### 📌 Summary of relevant files to modify/inspect

| Area | File(s) to extend/reference |
|------|-----------------------------|
| Data model | `CoreEntities.cs` (TenderAnalysis), `TabmsDbContext.cs` |
| DTOs | `DtoModels.cs`, `workflow.models.ts` |
| Services | `TenderAnalysisService.cs`, `AnalysisWorkflowService.cs` **+ new summary service** |
| AI | `AIOrchestrationService.cs`, prompt DB tables, admin UI (`admin.models.ts`) |
| Controllers | `TenderAnalysisController.cs`, possibly new `SummaryController.cs`, `DocumentsController.cs` |
| Front‑end | `documents.component.ts`, `workflow.component.ts`, `workflow.service.ts` |
| Tests | look within `tests/…` for existing pattern & create new ones. |
| Docs/plans | `MODULE-BOUNDARIES.md`, `ARCHITECTURE.md`, `.github/prompts/…` |

---

### ✅ Next steps for drafting an implementation plan

1. Agree on **where** the summary is stored and **when** it’s generated (upload vs. full analysis).
2. Define a **prompt** with sections: overview, criteria/requirements, equipment/setup, risks, other important points, 2‑3 pages length.
3. Add DB schema changes and corresponding EF migration.
4. Build the new service that orchestrates AI calls (reuse existing chunking logic from other modules if any).
5. Update controllers/DTOs and add front‑end UI for display/download.
6. Instrument logging/audit via `AIDecisionLog`.
7. Consider background job and real‑time UI updates.
8. Validate token limits and possibly implement chunk‑and‑summarize loop.

---

### 📌 Verification

1. **Backend**
   * Upload a long tender PDF.
   * Trigger `/api/TenderAnalysis/{id}/run`.
   * Inspect `TenderAnalyses` table – new row contains `DetailedSummary` roughly several paragraphs.
   * Call `GET /api/TenderAnalysis/{id}` and confirm DTO includes summary.
   * Call both `/summary` and `/summary/download` and verify content/file response.

2. **Frontend**
   * Upload document via UI, run analysis.
   * Workflow panel displays summary and “Download summary” saves a `.txt` file with the text.
   * Regenerate summary and see updated text.

3. **Tests**
   * Run `dotnet test` and front‑end test suite; all new tests pass.

4. **Edge cases**
   * Very large documents truncated gracefully.
   * Summary generation disabled via feature flag returns informative message.
   * Summary endpoint returns 404 if no analysis exists.

---

### Decisions

* **Summary stored on `TenderAnalysis`** – simpler than separate table; enough for MVP.
* **Plain‑text file download** – avoids PDF library complexity. PDF conversion may be added later.
* **Prompt hard‑coded initially** – easier to roll out; stored template can be managed in DB later.
* **Chunking deferred** – current orchestrator stub just echoes prompts; complex chunking can be added as an enhancement described in docs.
* **Generation triggered during analysis workflow** rather than in document parsing to reuse existing orchestration and avoid duplicated work.

---

This plan ties the user’s request directly into existing infrastructure (AI Orchestrator, workflow service, UI patterns) and ensures the new summary is visible, searchable, and downloadable.  
Once approved, implementation can begin with the model/migration changes and then progress through service, controller, and UI updates.
