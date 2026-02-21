using Core.EventBus.Base.Events;

namespace Core.EventBus.Base.Abstractions;

public interface IEventBus : IDisposable, IAsyncDisposable
{
    void Publish(IntegrationEvent @event);
    Task PublishAsync(IntegrationEvent @event);

    void Subscribe<TIntegrationEvent, TIntegrationEventHandler>() where TIntegrationEvent : IntegrationEvent where TIntegrationEventHandler : IIntegrationEventHandler<TIntegrationEvent>;
    Task SubscribeAsync<TIntegrationEvent, TIntegrationEventHandler>() where TIntegrationEvent : IntegrationEvent where TIntegrationEventHandler : IIntegrationEventHandler<TIntegrationEvent>;

    void UnSubscribe<TIntegrationEvent, TIntegrationEventHandler>() where TIntegrationEvent : IntegrationEvent where TIntegrationEventHandler : IIntegrationEventHandler<TIntegrationEvent>;
    Task UnSubscribeAsync<TIntegrationEvent, TIntegrationEventHandler>() where TIntegrationEvent : IntegrationEvent where TIntegrationEventHandler : IIntegrationEventHandler<TIntegrationEvent>;
}
