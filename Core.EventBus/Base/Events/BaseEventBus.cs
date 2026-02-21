using Core.EventBus.Base.Abstractions;
using Core.EventBus.Base.Helpers;
using Core.EventBus.Base.SubManagers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.EventBus.Base.Events;

public abstract class BaseEventBus : IEventBus
{
    public EventBusConfig EventBusConfig { get; set; }

    public readonly IServiceProvider ServiceProvider;
    public readonly IEventBusSubscriptionManager SubsManager;
    private readonly AsyncEventProcessor asyncEventProcessor;

    public BaseEventBus(EventBusConfig eventBusConfig, IServiceProvider serviceProvider)
    {
        EventBusConfig = eventBusConfig;
        ServiceProvider = serviceProvider;
        SubsManager = new InMemoryEventBusSubscriptionManager(ProcessEventName);
        
        var logger = serviceProvider.GetService<ILogger<AsyncEventProcessor>>();
        asyncEventProcessor = new AsyncEventProcessor(serviceProvider, logger);
    }

    public virtual string ProcessEventName(string eventName)
    {
        if (EventBusConfig.DeleteEventPrefix)
            eventName = eventName.TrimStart(EventBusConfig.EventNamePrefix.ToArray());

        if (EventBusConfig.DeleteEventSuffix)
            eventName = eventName.TrimEnd(EventBusConfig.EventNameSuffix.ToArray());

        return eventName;
    }

    public virtual string GetSubName(string eventName)
    {
        return $"{EventBusConfig.SubscriberClientAppName}.{ProcessEventName(eventName)}";
    }

    public virtual void Dispose()
    {
        EventBusConfig = null!;
        SubsManager.Clear();
    }

    public virtual async ValueTask DisposeAsync()
    {
        EventBusConfig = null!;
        await SubsManager.ClearAsync();
        GC.SuppressFinalize(this);
    }

    public async Task<bool> ProcessEvent(string eventName, string message)
    {
        return await asyncEventProcessor.ProcessEventAsync(eventName, message, SubsManager, EventBusConfig);
    }

    public async Task<bool> ProcessEventAsync(string eventName, string message, CancellationToken cancellationToken = default)
    {
        return await asyncEventProcessor.ProcessEventAsync(eventName, message, SubsManager, EventBusConfig, cancellationToken);
    }

    public abstract void Publish(IntegrationEvent @event);
    public abstract Task PublishAsync(IntegrationEvent @event);
    
    public abstract void Subscribe<TIntegrationEvent, TIntegrationEventHandler>()
        where TIntegrationEvent : IntegrationEvent
        where TIntegrationEventHandler : IIntegrationEventHandler<TIntegrationEvent>;
    
    public abstract Task SubscribeAsync<TIntegrationEvent, TIntegrationEventHandler>()
        where TIntegrationEvent : IntegrationEvent
        where TIntegrationEventHandler : IIntegrationEventHandler<TIntegrationEvent>;

    public abstract void UnSubscribe<TIntegrationEvent, TIntegrationEventHandler>()
        where TIntegrationEvent : IntegrationEvent
        where TIntegrationEventHandler : IIntegrationEventHandler<TIntegrationEvent>;
    
    public abstract Task UnSubscribeAsync<TIntegrationEvent, TIntegrationEventHandler>()
        where TIntegrationEvent : IntegrationEvent
        where TIntegrationEventHandler : IIntegrationEventHandler<TIntegrationEvent>;
}
