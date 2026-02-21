using Core.EventBus.Base.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace Core.EventBus.Base.Helpers;

public class AsyncEventProcessor(IServiceProvider serviceProvider, ILogger<AsyncEventProcessor>? logger = null)
{

    public async Task<bool> ProcessEventAsync(
        string eventName, 
        string message, 
        IEventBusSubscriptionManager subscriptionManager,
        EventBusConfig eventBusConfig,
        CancellationToken cancellationToken = default)
    {
        try
        {
            eventName = ProcessEventName(eventName, eventBusConfig);

            if (!subscriptionManager.HasSubscriptionsForEvent(eventName))
            {
                logger?.LogWarning("No subscriptions found for event: {EventName}", eventName);
                return false;
            }

            var subscriptions = subscriptionManager.GetHandlersForEvent(eventName);
            var processedCount = 0;

            using var scope = serviceProvider.CreateScope();
            
            foreach (var subscription in subscriptions)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    logger?.LogWarning("Event processing cancelled for event: {EventName}", eventName);
                    break;
                }

                try
                {
                    var handler = scope.ServiceProvider.GetService(subscription.HandlerType);
                    if (handler == null)
                    {
                        logger?.LogWarning("Handler not found for type: {HandlerType}", subscription.HandlerType.Name);
                        continue;
                    }

                    var eventType = subscriptionManager.GetEventTypeByName($"{eventBusConfig.EventNamePrefix}{eventName}{eventBusConfig.EventNameSuffix}");
                    if (eventType == null)
                    {
                        logger?.LogWarning("Event type not found for: {EventName}", eventName);
                        continue;
                    }

                    var integrationEvent = JsonConvert.DeserializeObject(message, eventType);
                    if (integrationEvent == null)
                    {
                        logger?.LogWarning("Failed to deserialize event: {EventName}", eventName);
                        continue;
                    }

                    // Asenkron handler'ı çağır
                    var concreteType = typeof(IIntegrationEventHandler<>).MakeGenericType(eventType);
                    var handleMethod = concreteType.GetMethod("Handle");
                    
                    if (handleMethod != null)
                    {
                        var task = (Task)handleMethod.Invoke(handler, new object[] { integrationEvent })!;
                        await task;
                        processedCount++;
                        
                        logger?.LogDebug("Successfully processed event {EventName} with handler {HandlerType}", 
                            eventName, subscription.HandlerType.Name);
                    }
                }
                catch (Exception ex)
                {
                    logger?.LogError(ex, "Error processing event {EventName} with handler {HandlerType}", 
                        eventName, subscription.HandlerType.Name);
                    // Hata durumunda diğer handler'ları da çalıştırmaya devam et
                }
            }

            logger?.LogInformation("Processed {ProcessedCount} handlers for event: {EventName}", processedCount, eventName);
            return processedCount > 0;
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Error processing event: {EventName}", eventName);
            return false;
        }
    }

    private static string ProcessEventName(string eventName, EventBusConfig eventBusConfig)
    {
        if (eventBusConfig.DeleteEventPrefix)
            eventName = eventName.TrimStart(eventBusConfig.EventNamePrefix.ToArray());

        if (eventBusConfig.DeleteEventSuffix)
            eventName = eventName.TrimEnd(eventBusConfig.EventNameSuffix.ToArray());

        return eventName;
    }
}
