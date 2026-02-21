using Core.EventBus.Base.Abstractions;
using Core.EventBus.Base.Events;

namespace Core.EventBus.Base.SubManagers;

public class InMemoryEventBusSubscriptionManager(Func<string, string> eventNameGetter) : IEventBusSubscriptionManager
{
    private readonly Dictionary<string, List<SubscriptionInfo>> handlers = new();
    private readonly List<Type> eventTypes = new();

    public event EventHandler<string> OnEventRemoved = delegate { };
    public event EventHandler<string> OnEventRemovedAsync = delegate { };
    public Func<string, string> eventNameGetter = eventNameGetter;

    public bool IsEmpty => !handlers.Keys.Any();

    public void AddSubscription<TIntegrationEvent, TIntegrationEventHandler>()
        where TIntegrationEvent : IntegrationEvent
        where TIntegrationEventHandler : IIntegrationEventHandler<TIntegrationEvent>
    {
        string? eventName = GetEventKey<TIntegrationEvent>();

        AddSubscription(typeof(TIntegrationEventHandler), eventName);

        if (!eventTypes.Contains(typeof(TIntegrationEvent)))
            eventTypes.Add(typeof(TIntegrationEvent));
    }

    public async Task AddSubscriptionAsync<TIntegrationEvent, TIntegrationEventHandler>()
        where TIntegrationEvent : IntegrationEvent
        where TIntegrationEventHandler : IIntegrationEventHandler<TIntegrationEvent>
    {
        await Task.Run(() => AddSubscription<TIntegrationEvent, TIntegrationEventHandler>());
    }

    public void Clear() => handlers.Clear();
    
    public async Task ClearAsync()
    {
        await Task.Run(() => handlers.Clear());
    }
    public string GetEventKey<TIntegrationEvent>()
        where TIntegrationEvent : IntegrationEvent
    {
        string eventName = typeof(TIntegrationEvent).Name;
        return eventNameGetter(eventName);
    }

    public Type GetEventTypeByName(string eventName) => eventTypes.SingleOrDefault(t => t.Name == eventName)!;
    public IEnumerable<SubscriptionInfo> GetHandlersForEvent<TIntegrationEvent>() where TIntegrationEvent : IntegrationEvent
    {
        string? key = GetEventKey<TIntegrationEvent>();
        return GetHandlersForEvent(key);
    }

    public IEnumerable<SubscriptionInfo> GetHandlersForEvent(string eventName) => handlers[eventName];
    public bool HasSubscriptionsForEvent<TIntegrationEvent>() where TIntegrationEvent : IntegrationEvent
    {
        string? key = GetEventKey<TIntegrationEvent>();
        return HasSubscriptionsForEvent(key);
    }

    public bool HasSubscriptionsForEvent(string eventName) => handlers.ContainsKey(eventName);
    public void RemoveSubscription<TIntegrationEvent, TIntegrationEventHandler>()
        where TIntegrationEvent : IntegrationEvent
        where TIntegrationEventHandler : IIntegrationEventHandler<TIntegrationEvent>
    {
        SubscriptionInfo? handlerToRemove = FindSubscriptionToRemove<TIntegrationEvent, TIntegrationEventHandler>();
        string? eventName = GetEventKey<TIntegrationEvent>();
        RemoveHandler(eventName, handlerToRemove);
    }

    public async Task RemoveSubscriptionAsync<TIntegrationEvent, TIntegrationEventHandler>()
        where TIntegrationEvent : IntegrationEvent
        where TIntegrationEventHandler : IIntegrationEventHandler<TIntegrationEvent>
    {
        await Task.Run(() => RemoveSubscription<TIntegrationEvent, TIntegrationEventHandler>());
    }

    private void RemoveHandler(string eventName, SubscriptionInfo subsToRemove)
    {
        if (subsToRemove != null) 
        {
            handlers[eventName].Remove(subsToRemove);

            if (!handlers[eventName].Any())
            {
                handlers.Remove(eventName);
                Type? eventType = eventTypes.SingleOrDefault(e => e.Name == eventName);
                if(eventType != null)
                    eventTypes.Remove(eventType);

                RaiseOnEventRemoved(eventName);
            }
        }
    }

    private void RaiseOnEventRemoved(string eventName)
    {
        EventHandler<string> handler = OnEventRemoved;
        handler?.Invoke(this, eventName);
        
        EventHandler<string> asyncHandler = OnEventRemovedAsync;
        asyncHandler?.Invoke(this, eventName);
    }

    private SubscriptionInfo FindSubscriptionToRemove<TIntegrationEvent, TIntegrationEventHandler>()
        where TIntegrationEvent : IntegrationEvent
        where TIntegrationEventHandler : IIntegrationEventHandler<TIntegrationEvent>
    {
        string? eventName = GetEventKey<TIntegrationEvent>();
        return FindSubscriptionToRemove(eventName, typeof(TIntegrationEventHandler));
    }

    private SubscriptionInfo FindSubscriptionToRemove(string eventName, Type handlerType)
    {
        if (HasSubscriptionsForEvent(eventName))
            return null!;

        return handlers[eventName].SingleOrDefault(s => s.HandlerType == handlerType)!;
    }

    private void AddSubscription(Type handlerType, string eventName)
    {
        if (!HasSubscriptionsForEvent(eventName))
            handlers.Add(eventName, new List<SubscriptionInfo>());

        if (handlers[eventName].Any(s => s.HandlerType == handlerType))
            throw new ArgumentException($"Handler Type {handlerType.Name} already registered for '{eventName}'", nameof(handlerType));

        handlers[eventName].Add(SubscriptionInfo.Typed(handlerType));
    }
}
