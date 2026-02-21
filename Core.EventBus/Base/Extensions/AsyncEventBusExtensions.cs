using Core.EventBus.Base.Abstractions;
using Core.EventBus.Base.Events;

namespace EventBus.Base.Extensions;

public static class AsyncEventBusExtensions
{
    public static async Task PublishWithResultAsync(this IEventBus eventBus, IntegrationEvent @event, CancellationToken cancellationToken = default)
    {
        await eventBus.PublishAsync(@event);
    }

    public static async Task SubscribeWithResultAsync<TIntegrationEvent, TIntegrationEventHandler>(
        this IEventBus eventBus, 
        CancellationToken cancellationToken = default)
        where TIntegrationEvent : IntegrationEvent 
        where TIntegrationEventHandler : IIntegrationEventHandler<TIntegrationEvent>
    {
        await eventBus.SubscribeAsync<TIntegrationEvent, TIntegrationEventHandler>();
    }

    public static async Task UnSubscribeWithResultAsync<TIntegrationEvent, TIntegrationEventHandler>(
        this IEventBus eventBus, 
        CancellationToken cancellationToken = default)
        where TIntegrationEvent : IntegrationEvent 
        where TIntegrationEventHandler : IIntegrationEventHandler<TIntegrationEvent>
    {
        await eventBus.UnSubscribeAsync<TIntegrationEvent, TIntegrationEventHandler>();
    }

    public static async ValueTask DisposeAsync(this IEventBus eventBus)
    {
        await eventBus.DisposeAsync();
    }
}