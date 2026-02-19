namespace TABMS.API.AI.SignalR;

using Microsoft.AspNetCore.SignalR;

public interface IJobStatusNotifier
{
    Task NotifyTenderStageAsync(Guid tenderId, string stage, string status, string message, int progress, CancellationToken cancellationToken = default);
}

public class SignalRJobStatusNotifier : IJobStatusNotifier
{
    private readonly IHubContext<global::JobStatusHub> _hubContext;
    private readonly ILogger<SignalRJobStatusNotifier> _logger;

    public SignalRJobStatusNotifier(IHubContext<global::JobStatusHub> hubContext, ILogger<SignalRJobStatusNotifier> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task NotifyTenderStageAsync(Guid tenderId, string stage, string status, string message, int progress, CancellationToken cancellationToken = default)
    {
        try
        {
            var payload = new
            {
                tenderId,
                stage,
                status,
                message,
                progress,
                timestamp = DateTime.UtcNow
            };

            await _hubContext.Clients.Group($"tender-{tenderId}")
                .SendAsync("TenderStageUpdated", payload, cancellationToken);

            await _hubContext.Clients.All
                .SendAsync("TenderStageUpdated", payload, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to broadcast tender stage update for {TenderId}", tenderId);
        }
    }
}
