namespace TABMS.API.DomainEvents;

using TABMS.API.Modules.TenderAnalysis.Services;
using TABMS.API.Modules.RiskEngine.Services;
using TABMS.API.Modules.CostEstimation.Services;
using TABMS.API.Modules.DecisionEngine.Services;
using TABMS.API.Modules.Intelligence.Services;

/// <summary>
/// In-memory domain event publisher for async event handling within monolith.
/// NOT distributed - handlers execute in same process.
/// Phase 2: Extract to Service Bus when needed.
/// </summary>
public class DomainEventPublisher : IDomainEventPublisher
{
    private readonly Dictionary<Type, List<Delegate>> _subscriptions = new();
    private readonly ILogger<DomainEventPublisher> _logger;

    public DomainEventPublisher(ILogger<DomainEventPublisher> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public void Subscribe<TEvent>(Func<TEvent, Task> handler) where TEvent : IDomainEvent
    {
        var eventType = typeof(TEvent);

        if (!_subscriptions.ContainsKey(eventType))
            _subscriptions[eventType] = new List<Delegate>();

        _subscriptions[eventType].Add(handler);
        _logger.LogInformation("Delegate subscribed to event: {EventType}", eventType.Name);
    }

    public void Subscribe<TEvent>(IDomainEventHandler<TEvent> handler) where TEvent : IDomainEvent
    {
        var eventType = typeof(TEvent);
        
        if (!_subscriptions.ContainsKey(eventType))
            _subscriptions[eventType] = new List<Delegate>();

        // Store handler as delegate for later invocation
        var handlerDelegate = new Func<TEvent, Task>(async e => await handler.HandleAsync(e));
        _subscriptions[eventType].Add(handlerDelegate);

        _logger.LogInformation("Handler subscribed to event: {EventType}", eventType.Name);
    }

    /// <summary>
    /// Publish event to all registered handlers.
    /// Handlers execute in same process (in-memory pub-sub).
    /// </summary>
    public async Task PublishAsync(IDomainEvent @event, CancellationToken cancellationToken = default)
    {
        var eventType = @event.GetType();
        _logger.LogInformation("Publishing domain event: {EventType}, AggregateId: {AggregateId}",
            eventType.Name, @event.AggregateId);

        if (!_subscriptions.ContainsKey(eventType))
        {
            _logger.LogDebug("No handlers registered for event: {EventType}", eventType.Name);
            return;
        }

        var handlers = _subscriptions[eventType];

        // Execute all handlers in parallel (non-blocking)
        var tasks = handlers
            .Select(async handler =>
            {
                try
                {
                    if (handler.DynamicInvoke(@event) is Task task)
                    {
                        await task;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error executing handler for event: {EventType}", eventType.Name);
                    // Don't re-throw - one handler failure shouldn't break others
                }
            });

        await Task.WhenAll(tasks);
        _logger.LogInformation("Event published successfully: {EventType}", eventType.Name);
    }

    public int GetSubscriberCount<TEvent>() where TEvent : IDomainEvent
    {
        var eventType = typeof(TEvent);
        return _subscriptions.TryGetValue(eventType, out var handlers) ? handlers.Count : 0;
    }
}

#region Example Handlers (Template for other modules)

/// <summary>
/// Example handler for DocumentParsedEvent.
/// Triggers TenderAnalysis when document is parsed.
/// </summary>
public class DocumentParsedEventHandler : IDomainEventHandler<DocumentParsedEvent>
{
    private readonly ILogger<DocumentParsedEventHandler> _logger;
    private readonly IServiceProvider _serviceProvider;

    public DocumentParsedEventHandler(ILogger<DocumentParsedEventHandler> logger, IServiceProvider serviceProvider)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
    }

    public async Task HandleAsync(DocumentParsedEvent @event, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("DocumentParsedEventHandler triggered for DocumentId: {@DocumentId}", @event.DocumentId);

        try
        {
            var tenderAnalysisService = _serviceProvider.GetRequiredService<ITenderAnalysisService>();
            await tenderAnalysisService.AnalyzeDocumentAsync(@event.DocumentId, cancellationToken);

            _logger.LogInformation("Tender analysis started for DocumentId: {@DocumentId}", @event.DocumentId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling DocumentParsedEvent");
            throw;
        }
    }
}

/// <summary>
/// Example handler for DeviationsFoundEvent.
/// Triggers RiskAssessment when compliance deviations found.
/// </summary>
public class DeviationsFoundEventHandler : IDomainEventHandler<DeviationsFoundEvent>
{
    private readonly ILogger<DeviationsFoundEventHandler> _logger;
    private readonly IServiceProvider _serviceProvider;

    public DeviationsFoundEventHandler(ILogger<DeviationsFoundEventHandler> logger, IServiceProvider serviceProvider)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
    }

    public async Task HandleAsync(DeviationsFoundEvent @event, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("DeviationsFoundEventHandler triggered. TenderId: {@TenderId}, DeviationCount: {Count}",
            @event.TenderId, @event.DeviationCount);

        try
        {
            var riskService = _serviceProvider.GetRequiredService<IRiskAssessmentService>();
            await riskService.AssessAsync(
                new Shared.DTOs.AssessRiskRequest { TenderId = @event.TenderId },
                @event.TenantId,
                "system",
                cancellationToken);

            _logger.LogInformation("Risk assessment started for TenderId: {@TenderId}", @event.TenderId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling DeviationsFoundEvent");
            throw;
        }
    }
}

/// <summary>
/// Example handler for BidDecisionMadeEvent.
/// Updates Dashboard and logs audit trail.
/// </summary>
public class BidDecisionMadeEventHandler : IDomainEventHandler<BidDecisionMadeEvent>
{
    private readonly ILogger<BidDecisionMadeEventHandler> _logger;
    private readonly IServiceProvider _serviceProvider;

    public BidDecisionMadeEventHandler(ILogger<BidDecisionMadeEventHandler> logger, IServiceProvider serviceProvider)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
    }

    public async Task HandleAsync(BidDecisionMadeEvent @event, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("BidDecisionMadeEventHandler triggered. TenderId: {@TenderId}, Decision: {Decision}",
            @event.TenderId, @event.Decision);

        try
        {
            var intelligenceService = _serviceProvider.GetRequiredService<IIntelligenceService>();
            await intelligenceService.RefreshSimilarityAsync(@event.TenderId, @event.TenantId, "system", 5, cancellationToken);

            _logger.LogInformation("Bid decision event processed for TenderId: {@TenderId}", @event.TenderId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling BidDecisionMadeEvent");
            throw;
        }
    }
}

public class RiskAssessmentCompletedEventHandler : IDomainEventHandler<RiskAssessmentCompletedEvent>
{
    private readonly ILogger<RiskAssessmentCompletedEventHandler> _logger;
    private readonly IServiceProvider _serviceProvider;

    public RiskAssessmentCompletedEventHandler(ILogger<RiskAssessmentCompletedEventHandler> logger, IServiceProvider serviceProvider)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
    }

    public async Task HandleAsync(RiskAssessmentCompletedEvent @event, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("RiskAssessmentCompletedEventHandler triggered for TenderId: {TenderId}", @event.TenderId);

        try
        {
            var costService = _serviceProvider.GetRequiredService<ICostEstimationService>();
            await costService.EstimateAsync(
                new Shared.DTOs.EstimateCostRequest
                {
                    TenderId = @event.TenderId,
                    PricingStrategy = "Standard"
                },
                @event.TenantId,
                "system",
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling RiskAssessmentCompletedEvent for TenderId: {TenderId}", @event.TenderId);
            throw;
        }
    }
}

public class CostEstimationCompletedEventHandler : IDomainEventHandler<CostEstimationCompletedEvent>
{
    private readonly ILogger<CostEstimationCompletedEventHandler> _logger;
    private readonly IServiceProvider _serviceProvider;

    public CostEstimationCompletedEventHandler(ILogger<CostEstimationCompletedEventHandler> logger, IServiceProvider serviceProvider)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
    }

    public async Task HandleAsync(CostEstimationCompletedEvent @event, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("CostEstimationCompletedEventHandler triggered for TenderId: {TenderId}", @event.TenderId);

        try
        {
            var decisionService = _serviceProvider.GetRequiredService<IBidDecisionService>();
            await decisionService.GenerateRecommendationAsync(@event.TenderId, @event.TenantId, "system", cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling CostEstimationCompletedEvent for TenderId: {TenderId}", @event.TenderId);
            throw;
        }
    }
}

#endregion
