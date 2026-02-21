using Core.EventBus.Base.Events;

namespace Core.EventBus.Base.Abstractions;

public interface IEventBusSubscriptionManager
{
    bool IsEmpty { get; }

    event EventHandler<string> OnEventRemoved;
    event EventHandler<string> OnEventRemovedAsync;

    void AddSubscription<TIntegrationEvent, TIntegrationEventHandler>() where TIntegrationEvent : IntegrationEvent where TIntegrationEventHandler : IIntegrationEventHandler<TIntegrationEvent>;
    Task AddSubscriptionAsync<TIntegrationEvent, TIntegrationEventHandler>() where TIntegrationEvent : IntegrationEvent where TIntegrationEventHandler : IIntegrationEventHandler<TIntegrationEvent>;

    void RemoveSubscription<TIntegrationEvent, TIntegrationEventHandler>() where TIntegrationEvent : IntegrationEvent where TIntegrationEventHandler : IIntegrationEventHandler<TIntegrationEvent>;
    Task RemoveSubscriptionAsync<TIntegrationEvent, TIntegrationEventHandler>() where TIntegrationEvent : IntegrationEvent where TIntegrationEventHandler : IIntegrationEventHandler<TIntegrationEvent>;

    bool HasSubscriptionsForEvent<TIntegrationEvent>() where TIntegrationEvent : IntegrationEvent;

    bool HasSubscriptionsForEvent(string eventName);

    Type GetEventTypeByName(string eventName);

    void Clear();
    Task ClearAsync();

    IEnumerable<SubscriptionInfo> GetHandlersForEvent<TIntegrationEvent>() where TIntegrationEvent : IntegrationEvent;

    IEnumerable<SubscriptionInfo> GetHandlersForEvent(string eventName);

    string GetEventKey<TIntegrationEvent>() where TIntegrationEvent : IntegrationEvent;
}
