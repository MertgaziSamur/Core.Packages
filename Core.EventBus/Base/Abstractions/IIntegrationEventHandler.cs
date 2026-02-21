using Core.EventBus.Base.Events;

namespace Core.EventBus.Base.Abstractions;

public interface IIntegrationEventHandler<TIntegrationEvent> : IntegrationEventHandler where TIntegrationEvent : IntegrationEvent
{
    Task Handle(TIntegrationEvent @event);
}