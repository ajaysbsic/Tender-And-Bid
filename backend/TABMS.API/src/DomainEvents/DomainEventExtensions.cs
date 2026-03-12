namespace TABMS.API.DomainEvents;

/// <summary>
/// Extension methods for domain event publisher registration.
/// Auto-discovers and registers all IDomainEventHandler<T> implementations.
/// </summary>
public static class DomainEventExtensions
{
    /// <summary>
    /// Registers domain event publisher and auto-discovers all event handlers via reflection.
    /// 
    /// Example usage in Program.cs:
    ///     builder.Services.AddDomainEventHandlers();
    /// </summary>
    public static IServiceCollection AddDomainEventHandlers(this IServiceCollection services)
    {
        // Register the publisher
        services.AddSingleton<IDomainEventPublisher, DomainEventPublisher>();

        // Auto-discover and register all IDomainEventHandler<T> implementations
        var handlerInterfaceType = typeof(IDomainEventHandler<>);
        var handlers = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(GetLoadableTypes)
            .Where(p => 
                !p.IsAbstract && 
                !p.IsInterface && 
                p.GetInterfaces().Any(i => 
                    i.IsGenericType && 
                    i.GetGenericTypeDefinition() == handlerInterfaceType
                )
            );

        foreach (var handler in handlers)
        {
            var interfaceType = handler.GetInterfaces()
                .FirstOrDefault(i => 
                    i.IsGenericType && 
                    i.GetGenericTypeDefinition() == handlerInterfaceType
                );

            if (interfaceType != null)
            {
                services.AddScoped(interfaceType, handler);
            }
        }

        // Initialize publisher with discovered handlers
        services.AddHostedService<DomainEventHandlerInitializer>();

        return services;
    }

    private static IEnumerable<Type> GetLoadableTypes(System.Reflection.Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (System.Reflection.ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(t => t != null).Cast<Type>();
        }
        catch
        {
            return [];
        }
    }
}

/// <summary>
/// Hosted service to initialize domain event publisher with discovered handlers on application startup.
/// </summary>
public class DomainEventHandlerInitializer : IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IDomainEventPublisher _eventPublisher;
    private readonly ILogger<DomainEventHandlerInitializer> _logger;

    public DomainEventHandlerInitializer(
        IServiceProvider serviceProvider,
        IDomainEventPublisher eventPublisher,
        ILogger<DomainEventHandlerInitializer> logger)
    {
        _serviceProvider = serviceProvider;
        _eventPublisher = eventPublisher;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Initializing domain event handlers...");

        var handlerInterfaceType = typeof(IDomainEventHandler<>);
        var handlerTypes = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(GetLoadableTypes)
            .Where(t => !t.IsAbstract && !t.IsInterface)
            .SelectMany(t => t.GetInterfaces()
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == handlerInterfaceType)
                .Select(i => new { HandlerType = t, InterfaceType = i, EventType = i.GetGenericArguments()[0] }))
            .ToList();

        var registerMethod = GetType().GetMethod(nameof(RegisterHandler), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var registered = 0;

        using var scope = _serviceProvider.CreateScope();
        foreach (var descriptor in handlerTypes)
        {
            var handlerInstance = scope.ServiceProvider.GetService(descriptor.InterfaceType);
            if (handlerInstance == null || registerMethod == null)
            {
                continue;
            }

            var genericRegister = registerMethod.MakeGenericMethod(descriptor.EventType);
            genericRegister.Invoke(this, new[] { handlerInstance, cancellationToken });
            registered++;
        }

        _logger.LogInformation("Domain event initialization complete. Registered {HandlerCount} handlers", registered);
        await Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private void RegisterHandler<TEvent>(IDomainEventHandler<TEvent> handler, CancellationToken cancellationToken) where TEvent : IDomainEvent
    {
        _eventPublisher.Subscribe<TEvent>(domainEvent => handler.HandleAsync(domainEvent, cancellationToken));
    }

    private static IEnumerable<Type> GetLoadableTypes(System.Reflection.Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (System.Reflection.ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(t => t != null).Cast<Type>();
        }
        catch
        {
            return [];
        }
    }
}
