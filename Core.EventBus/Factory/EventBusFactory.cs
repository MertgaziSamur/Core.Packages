using Core.EventBus.AzureServiceBus;
using Core.EventBus.Base;
using Core.EventBus.Base.Abstractions;
using Core.EventBus.RabbitMQ;

namespace Core.EventBus.Factory;

public static class EventBusFactory
{
    public static IEventBus Create(EventBusConfig config, IServiceProvider serviceProvider)
    {
        return config.EventBusType switch
        {
            EventBusType.AzureServiceBus => new EventBusServiceBus(config, serviceProvider),
            _ => new EventBusRabbitMQ(config, serviceProvider)
        };
    }
}