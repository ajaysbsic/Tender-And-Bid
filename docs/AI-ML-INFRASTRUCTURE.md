# TABMS AI/ML Infrastructure Requirements

**Implementation status is mixed: architectural foundations exist, and core tender-intake/summary workflow is being corrected in phases.**

## Current correction focus (Phase 1 stabilization)

- Remove deadline as a required user input at tender intake.
- Extract deadline from tender documents and continue with `NotFound` when unavailable.
- Standardize AI output into mandatory tender categories with optional discovered categories.
- Move summary output toward a concise downloadable report contract.
- Improve large-document handling and chunked processing for high-page tenders.

## The 10 Core Requirements

### ✅ 1. AI Orchestration Service
**No direct OpenAI calls from any module.**

Central hub funnels all AI requests:
- Single responsibility: manage OpenAI interaction
- Handles: prompt versioning, token tracking, security, routing
- Supports multiple use‑cases (analysis, compliance, risk, **tender summaries**)
- All modules call `IAIOrchestrator` (never call OpenAI directly)

```csharp
public interface IAIOrchestrator
{
    Task<AIResponse> ExecuteAsync(AIRequest request, string tenantId);
}
```

**Why:** Centralized control, single point of security, easy to swap AI providers (Phase 2).

---

### ✅ 2. Async Processing + Background Jobs
**Hangfire (local) + Service Bus (cloud)**

Long-running workflows don't block API:
- Document parsing (100MB PDF → 5 minutes)
- AI analysis (multiple LLM calls → queue)
- Document summaries (long‑form narrative generated after parsing)
- Batch scoring (1000 tenders → hourly job)

```csharp
// Hangfire (local dev)
public class DocumentParsingJob
{
    [AutomaticRetry(Attempts = 3)]
    public async Task ParseDocumentAsync(Guid documentId)
    {
        // 5 minute job runs in background
    }
}

// Enqueue
_backgroundJobService.Enqueue(() => _parser.ParseDocumentAsync(docId));
```

**Frontend waits via SignalR:** Real-time update when job completes.

---

### ✅ 3. Prompt Versioning
**Competitive advantage: A/B testing, rollback, learning.**

Every prompt version is stored + audited:
- PromptVersion 1: "Initial competitive prompt"
- PromptVersion 2: "Refined for accuracy"
- PromptVersion 3: "Optimized for speed"

```csharp
public class PromptVersion
{
    public int VersionNumber { get; set; }
    public string PromptText { get; set; }
    public bool IsActive { get; set; }
    public double? SuccessRate { get; set; }  // Learned from feedback
    public int TimesUsed { get; set; }
}
```

**Why:** Track what works, roll back fast, A/B test new approaches.

---

### ✅ 4. Document Intelligence
**Structured metadata, embeddings, semantic search foundation.**

Not just "extract text" — extract **meaning**:
- Clauses: Contract terms, payment conditions, SLAs
- Requirements: QTY, specs, deadlines
- Metadata: Competitiveness, risk factors, similarity signals
- Embeddings: Store for Phase 2 semantic search

```csharp
public class Clause
{
    public Guid ClauseId { get; set; }
    public Guid DocumentId { get; set; }
    public string ClauseText { get; set; }
    public string Type { get; set; }  // "Term", "Condition", "Requirement"
    public Vector? Embedding { get; set; }  // Phase 2: SQL Server vectors
}
```

---

### ✅ 5. Vector Database
**SQL Server vector extension for embeddings.**

Phase 1: Prepare (store embeddings, don't use yet)
Phase 2: Semantic search (find similar clauses, requirements)

```csharp
// Future Phase 2 query
var similarClauses = await _context.Clauses
    .Where(c => c.Embedding != null)
    .OrderBy(c => EF.Functions.VectorDistance(c.Embedding, userEmbedding))
    .Take(5)
    .ToListAsync();
```

---

### ✅ 6. Configurable Rule Engine
**DB-driven business logic. Zero hardcoding.**

Rules live in database, not code:

```csharp
public class RuleDefinition
{
    public string Id { get; set; }  // "COMPLIANCE_ISO_27001"
    public string Description { get; set; }
    public string RuleExpression { get; set; }  // "Supplier.HasCertificate('ISO27001')"
    public string Severity { get; set; }  // "Critical", "High", "Medium"
    public decimal CostImpact { get; set; }
}
```

**Execution:**
```csharp
var result = await _ruleEngine.EvaluateAsync(
    ruleSetId: "COMPLIANCE_MATRIX_EU",  // Load from DB
    context: new { Supplier = supplier, Project = project }
);
```

**Why:** Business rules change without code deployment. LOTAM-ready.

---

### ✅ 7. Observability & Audit
**Decision logs, confidence scores, audit trail.**

Every AI action is logged:

```csharp
public class AIDecisionLog
{
    public Guid Id { get; set; }
    public string UseCase { get; set; }  // "TenderAnalysis"
    public string Prompt { get; set; }
    public string Response { get; set; }
    public double ConfidenceScore { get; set; }  // 0-1
    public int TokensUsed { get; set; }
    public int PromptVersion { get; set; }
    public string? FeedbackRating { get; set; }  // Positive/Negative/Neutral
}
```

**Why:** Understand AI behavior, learn from feedback, comply with audits.

---

### ✅ 8. Feature Toggles
**Safe rollout of new features.**

Roll out LOTAM, negotiation AI, new scoring logic **gradually**:

```csharp
public interface IFeatureToggleService
{
    bool IsEnabled(string featureName, string tenantId);
}

// In controller
if (_featureToggleService.IsEnabled("LOTAM", currentTenantId))
{
    // Use country-specific rules
    result = await _ruleEngine.EvaluateAsync("LOTAM_SPECIFIC_RULES");
}
else
{
    // Use default rules
    result = await _ruleEngine.EvaluateAsync("DEFAULT_RULES");
}
```

**Why:** Canary releases, A/B testing, instant disable if issues.

---

### ✅ 9. Knowledge Graph Mindset
**Relationships for future predictive analytics.**

Database design enables graph queries in Phase 2:

```
Supplier --[HasCertification]--> Standard
Supplier --[WonBid]--> Tender
Tender --[HasClause]--> Clause
Clause --[Similar]--> Clause  // Phase 2: semantic similarity
```

**Why:** Foundation for predictive models (win probability, risk patterns).

---

### ✅ 10. AI Security
**Prompt injection guards, PII detection, validation.**

Multi-layered security:

```csharp
public class AISecurityService
{
    // Detect common injection attacks
    public bool IsPromptSafe(string userInput)
    {
        var injectionPatterns = new[] { "DROP TABLE", "UNION SELECT", "'; --" };
        return !injectionPatterns.Any(p => userInput.Contains(p, StringComparison.OrdinalIgnoreCase));
    }

    // Detect PII (email, phone, SSN)
    public List<string> DetectPII(string text)
    {
        var patterns = new Dictionary<string, string>
        {
            { "Email", @"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}" },
            { "Phone", @"\b\d{3}[-.]?\d{3}[-.]?\d{4}\b" },
            { "SSN", @"\b\d{3}-\d{2}-\d{4}\b" }
        };
        // Detect and mask
    }

    // Validate response (sanity checks)
    public bool IsResponseValid(AIResponse response)
    {
        return response.ConfidenceScore >= 0 && response.ConfidenceScore <= 1 &&
               !string.IsNullOrWhiteSpace(response.Content) &&
               response.TokensUsed > 0;
    }
}
```

---

## 🌟 Bonus: Tender Similarity Engine

**Day-1 implementation: TF-IDF + keyword overlap.**

Find similar past tenders (no semantic search yet):

```csharp
public interface ISimilarityEngineService
{
    // TF-IDF scoring
    Task<double> CalculateSimilarityAsync(Guid tenderId1, Guid tenderId2);
    
    // Find top-N similar tenders
    Task<List<SimilarTender>> FindSimilarAsync(Guid tenderId, int topN = 5);
}

public class SimilarTender
{
    public Guid TenderId { get; set; }
    public double SimilarityScore { get; set; }  // 0-1
    public BidOutcome? WinOutcome { get; set; }  // Won, Lost
    public decimal ProposedPrice { get; set; }
    public double RiskScore { get; set; }
}
```

**Algorithm (Phase 1):**
1. Extract keywords (nltk/stopword removal)
2. TF-IDF vectorization
3. Cosine similarity
4. Cache in Redis

**Phase 2 Enhancement:**
- SQL Server vector embeddings
- Semantic similarity (OpenAI embeddings)
- Clause-level matching
- **87%+ accuracy target**

---

## Implementation Timeline (Phase 1)

### Sprint 3-5: AI/ML Core Services
**Weeks 3-5 (estimated 2 developers)**

- **Week 3:** AIOrchestrator + Prompt Versioning
- **Week 4:** RuleEngine + BackgroundJobProcessor
- **Week 5:** SimilarityEngine + Feature Toggles

---

## Monitoring & Observability

### Key Metrics to Track

```csharp
public class AIMetrics
{
    public int TokensPerTender { get; set; }  // Track cost
    public double AverageConfidenceScore { get; set; }
    public int SuccessfulDecisions { get; set; }
    public int FailedDecisions { get; set; }
    public TimeSpan AverageProcessingTime { get; set; }
    public double SimilarityEngineAccuracy { get; set; }  // vs. human assessment
}
```

### Logging Strategy

**Structured logging (Serilog):**
```csharp
_logger.Information("AI decision made: {@Decision}", new
{
    TenderId = tenderId,
    UseCase = "RiskScoring",
    Score = 72.5,
    ConfidenceScore = 0.89,
    TokensUsed = 1500,
    ProcessingTimeMs = 2340
});
```

---

## Cost Optimization

### OpenAI Costs (Estimate)
- **GPT-4**: $0.03 per 1K input tokens, $0.06 per 1K output tokens
- **Tender Analysis**: ~2000 tokens average → $0.12 per tender
- **1000 tenders/month**: $120/month (AI costs)

### Budget Controls
- Token limits: Set max tokens per API call
- Rate limiting: X requests per minute
- Cost tracking: Log every AI call with token count
- Alerts: Notify if daily spend exceeds threshold

```csharp
public class TokenTrackingService
{
    public async Task<AIResponse> ExecuteWithLimitAsync(AIRequest request)
    {
        if (_dailyTokens + request.MaxTokens > MAX_DAILY_TOKENS)
            throw new TokenBudgetExceededException();
        
        var response = await _openAiClient.CreateCompletionAsync(request);
        _dailyTokens += response.TokensUsed;
        
        _logger.Information("Tokens used: {Tokens}, Daily total: {DailyTotal}", 
            response.TokensUsed, _dailyTokens);
        
        return response;
    }
}
```

---

## Phase 2 Enhancements (Not in MVP)

- **Semantic Search:** SQL Server vectors + OpenAI embeddings
- **Fine-tuning:** Train GPT-3.5 on company tenders
- **GraphQL:** Query relationships (supplier → certifications → standards)
- **ML Pipeline:** Predictive win probability model
- **NLP:** Multi-language support (LOTAM)
- **Feedback Loop:** Automatic prompt optimization based on feedback

---

## Success Criteria (Phase 1)

✓ AIOrchestrator prevents direct OpenAI calls
✓ All AI decisions logged with confidence score
✓ Prompt versioning working (A/B testing ready)
✓ Rule engine DB-driven (no hardcoding)
✓ Similarity engine 87%+ accurate
✓ Feature toggles enable LOTAM rollout
✓ Zero security breaches in AI layer
✓ <2 second avg latency for AI calls

---

## References

- OpenAI API Docs: https://platform.openai.com/docs/api-reference
- Prompt Engineering: https://platform.openai.com/docs/guides/prompt-engineering
- Token Counting: https://platform.openai.com/docs/guides/tokens
- Semantic Search: https://learn.microsoft.com/en-us/sql/relational-databases/vectors/vector-searches
- RAG Pattern: https://learn.microsoft.com/en-us/azure/ai-services/openai/concepts/retrieval-augmented-generation

---

**All 10 requirements integrated from day-1. No technical debt.**
