namespace TABMS.API.DomainEvents;

/// <summary>
/// Domain event base interface. All domain events must implement this.
/// </summary>
public interface IDomainEvent
{
    /// <summary>
    /// Unique identifier for this event instance (GUID).
    /// </summary>
    Guid EventId { get; }

    /// <summary>
    /// Aggregate/entity this event is related to.
    /// </summary>
    Guid AggregateId { get; }

    /// <summary>
    /// Timestamp when the event occurred (UTC).
    /// </summary>
    DateTime OccurredAt { get; }

    /// <summary>
    /// Tenant ID for multi-tenant isolation.
    /// </summary>
    string TenantId { get; }

    /// <summary>
    /// Type name of the event for logging and tracing.
    /// </summary>
    string EventType { get; }
}

/// <summary>
/// Base class for domain events. Provides common properties and initialization.
/// </summary>
public abstract class DomainEventBase : IDomainEvent
{
    public Guid EventId { get; private set; } = Guid.NewGuid();
    public abstract Guid AggregateId { get; }
    public DateTime OccurredAt { get; } = DateTime.UtcNow;
    public required string TenantId { get; set; }
    public virtual string EventType => GetType().Name;
}

/// <summary>
/// Publisher for domain events - internal async messaging within monolith.
/// Phase 1: In-memory pub-sub using delegates
/// Phase 2: Extract to Azure Service Bus with event topic subscriptions
/// </summary>
public interface IDomainEventPublisher
{
    /// <summary>
    /// Publish a domain event to all registered handlers.
    /// Handlers execute in parallel (non-blocking).
    /// </summary>
    Task PublishAsync(IDomainEvent @event, CancellationToken cancellationToken = default);

    /// <summary>
    /// Subscribe a handler to domain events of a specific type.
    /// </summary>
    void Subscribe<TEvent>(Func<TEvent, Task> handler) where TEvent : IDomainEvent;

    /// <summary>
    /// Subscribe an event handler implementation to events of a specific type.
    /// </summary>
    void Subscribe<TEvent>(IDomainEventHandler<TEvent> handler) where TEvent : IDomainEvent;

    /// <summary>
    /// Gets subscriber count for diagnostics.
    /// </summary>
    int GetSubscriberCount<TEvent>() where TEvent : IDomainEvent;
}

/// <summary>
/// Handler interface for processing domain events.
/// Implementations must inherit from this generic interface.
/// </summary>
public interface IDomainEventHandler<in TEvent> where TEvent : IDomainEvent
{
    /// <summary>
    /// Asynchronously handles the domain event.
    /// </summary>
    Task HandleAsync(TEvent @event, CancellationToken cancellationToken = default);
}

#region Domain Events Contract

/// <summary>
/// Fired when a document is uploaded and successfully parsed via OCR.
/// Triggers: TenderAnalysisService.AnalyzeDocumentAsync()
/// </summary>
public class DocumentParsedEvent : DomainEventBase
{
    public required Guid DocumentId { get; set; }
    public required Guid TenderId { get; set; }
    public required string DocumentName { get; set; }
    public required string ExtractedText { get; set; }
    public Dictionary<string, object>? Metadata { get; set; }
    public override Guid AggregateId => DocumentId;
}

/// <summary>
/// Fired when compliance engine finds deviations from contract terms.
/// Triggers: RiskEngineService.AssessRiskAsync()
/// </summary>
public class DeviationsFoundEvent : DomainEventBase
{
    public required Guid ComplianceCheckId { get; set; }
    public required Guid TenderId { get; set; }
    public List<string> Deviations { get; set; } = new();
    public int DeviationCount { get; set; }
    public override Guid AggregateId => ComplianceCheckId;
}

/// <summary>
/// Fired when cost estimation is completed for a tender.
/// Triggers: DecisionEngine to update bid recommendation.
/// </summary>
public class CostEstimationCompletedEvent : DomainEventBase
{
    public required Guid CostSheetId { get; set; }
    public required Guid TenderId { get; set; }
    public decimal TotalCost { get; set; }
    public decimal ProposedMargin { get; set; }
    public override Guid AggregateId => CostSheetId;
}

/// <summary>
/// Fired when risk assessment is completed.
/// Triggers: Dashboard updates, Notifications to stakeholders
/// </summary>
public class RiskAssessmentCompletedEvent : DomainEventBase
{
    public required Guid RiskAssessmentId { get; set; }
    public required Guid TenderId { get; set; }
    public decimal OverallRiskScore { get; set; }
    public string RiskLevel { get; set; } = "Medium"; // "Critical", "High", "Medium", "Low"
    public List<string> KeyRisks { get; set; } = new();
    public override Guid AggregateId => RiskAssessmentId;
}

/// <summary>
/// Fired when final bid recommendation is made.
/// Triggers: Dashboard update, Audit logging, Notifications
/// </summary>
public class BidDecisionMadeEvent : DomainEventBase
{
    public required Guid BidDecisionId { get; set; }
    public required Guid TenderId { get; set; }
    public required string Decision { get; set; } // "Bid", "No Bid", "Hold"
    public decimal WinProbability { get; set; }
    public decimal OverallScore { get; set; }
    public string? Justification { get; set; }
    public override Guid AggregateId => BidDecisionId;
}

/// <summary>
/// Fired when similar historical tenders are identified.
/// Used for decision making and cost estimation validation.
/// </summary>
public class SimilarTenderFoundEvent : DomainEventBase
{
    public required Guid CurrentTenderId { get; set; }
    public required Guid HistoricalTenderId { get; set; }
    public decimal SimilarityScore { get; set; }
    public string? HistoricalOutcome { get; set; } // "Won", "Lost", "Withdrew"
    public decimal HistoricalBidPrice { get; set; }
    public override Guid AggregateId => CurrentTenderId;
}

/// <summary>
/// Fired when a tender analysis milestone is reached.
/// Tracks progress through analysis pipeline.
/// </summary>
public class TenderAnalysisProgressEvent : DomainEventBase
{
    public required Guid TenderId { get; set; }
    public required string Stage { get; set; } // "DocumentParsing", "Compliance", "CostEstimation", "RiskAssessment", "BidDecision"
    public int ProgressPercentage { get; set; }
    public string? Message { get; set; }
    public override Guid AggregateId => TenderId;
}

#endregion
