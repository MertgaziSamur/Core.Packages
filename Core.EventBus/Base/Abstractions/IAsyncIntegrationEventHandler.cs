using Core.EventBus.Base.Events;

namespace Core.EventBus.Base.Abstractions;

public interface IAsyncIntegrationEventHandler<TIntegrationEvent> : IntegrationEventHandler 
    where TIntegrationEvent : IntegrationEvent
{
    Task HandleAsync(TIntegrationEvent @event, CancellationToken cancellationToken = default);
}
