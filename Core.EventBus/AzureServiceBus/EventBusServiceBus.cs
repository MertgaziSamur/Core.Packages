using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;
using Core.EventBus.Base;
using Core.EventBus.Base.Events;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using System.Text;

namespace Core.EventBus.AzureServiceBus;

public class EventBusServiceBus : BaseEventBus
{
    private ServiceBusSender _topicSender = null!;
    private ServiceBusAdministrationClient _administrationClient;
    private readonly ILogger<EventBusServiceBus> _logger;
    private readonly Dictionary<string, ServiceBusProcessor> _processors;

    public EventBusServiceBus(EventBusConfig eventBusConfig, IServiceProvider serviceProvider) : base(eventBusConfig, serviceProvider)
    {
        _logger = serviceProvider.GetService(typeof(ILogger<EventBusServiceBus>)) as ILogger<EventBusServiceBus> ?? 
                  throw new ArgumentNullException(nameof(serviceProvider), "ILogger<EventBusServiceBus> is required");
        
        _administrationClient = new ServiceBusAdministrationClient(eventBusConfig.EventBusConnectionString);
        _processors = new Dictionary<string, ServiceBusProcessor>();
        
        InitializeTopicSender();
    }

    private void InitializeTopicSender()
    {
        var client = new ServiceBusClient(EventBusConfig.EventBusConnectionString);
        _topicSender = client.CreateSender(EventBusConfig.DefaultTopicName);
        
        // Topic'i oluştur
        CreateTopicIfNotExistsAsync().GetAwaiter().GetResult();
    }

    public override void Publish(IntegrationEvent @event)
    {
        PublishAsync(@event).GetAwaiter().GetResult();
    }

    public override async Task PublishAsync(IntegrationEvent @event)
    {
        try
        {
            string eventName = @event.GetType().Name;
        eventName = ProcessEventName(eventName);

        string eventStr = JsonConvert.SerializeObject(@event);
            var messageBody = Encoding.UTF8.GetBytes(eventStr);

            var message = new ServiceBusMessage(messageBody)
        {
            MessageId = Guid.NewGuid().ToString(),
                Subject = eventName,
                ContentType = "application/json"
            };

            await _topicSender.SendMessageAsync(message);
            _logger.LogInformation("Event published successfully: {EventName} with ID: {EventId}", eventName, @event.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error publishing event: {EventId}", @event.Id);
            throw;
        }
    }

    public override void Subscribe<TIntegrationEvent, TIntegrationEventHandler>()
    {
        SubscribeAsync<TIntegrationEvent, TIntegrationEventHandler>().GetAwaiter().GetResult();
    }

    public override async Task SubscribeAsync<TIntegrationEvent, TIntegrationEventHandler>()
    {
        string eventName = typeof(TIntegrationEvent).Name;
        eventName = ProcessEventName(eventName);

        if (!SubsManager.HasSubscriptionsForEvent(eventName))
        {
            await CreateSubscriptionIfNotExistsAsync(eventName);
            await CreateProcessorIfNotExistsAsync(eventName);
        }

        _logger.LogInformation("Subscribing to event {EventName} with {EventHandler}", eventName, typeof(TIntegrationEventHandler).Name);
        await SubsManager.AddSubscriptionAsync<TIntegrationEvent, TIntegrationEventHandler>();
    }

    public override void UnSubscribe<TIntegrationEvent, TIntegrationEventHandler>()
    {
        UnSubscribeAsync<TIntegrationEvent, TIntegrationEventHandler>().GetAwaiter().GetResult();
    }

    public override async Task UnSubscribeAsync<TIntegrationEvent, TIntegrationEventHandler>()
    {
        string eventName = typeof(TIntegrationEvent).Name;
        eventName = ProcessEventName(eventName);

        try
        {
            // Processor'ı durdur ve temizle
            if (_processors.TryGetValue(eventName, out var processor))
            {
                await processor.StopProcessingAsync();
                await processor.DisposeAsync();
                _processors.Remove(eventName);
            }

            // Subscription'ı sil
            string subscriptionName = GetSubName(eventName);
            await _administrationClient.DeleteSubscriptionAsync(EventBusConfig.DefaultTopicName, subscriptionName);
            
            _logger.LogInformation("Unsubscribed from event {EventName}", eventName);
        }
        catch (ServiceBusException ex) when (ex.Reason == ServiceBusFailureReason.MessagingEntityNotFound)
        {
            _logger.LogWarning("The messaging entity {EventName} could not be found", eventName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error unsubscribing from event {EventName}", eventName);
            throw;
        }

        await SubsManager.RemoveSubscriptionAsync<TIntegrationEvent, TIntegrationEventHandler>();
    }

    private async Task CreateTopicIfNotExistsAsync()
    {
        try
        {
            if (!await _administrationClient.TopicExistsAsync(EventBusConfig.DefaultTopicName))
            {
                var topicOptions = new CreateTopicOptions(EventBusConfig.DefaultTopicName)
                {
                    MaxSizeInMegabytes = 1024,
                    DefaultMessageTimeToLive = TimeSpan.FromDays(7)
                };
                
                await _administrationClient.CreateTopicAsync(topicOptions);
                _logger.LogInformation("Created topic: {TopicName}", EventBusConfig.DefaultTopicName);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating topic: {TopicName}", EventBusConfig.DefaultTopicName);
            throw;
        }
    }

    private async Task CreateSubscriptionIfNotExistsAsync(string eventName)
    {
        string subscriptionName = GetSubName(eventName);
        
        try
        {
            if (!await _administrationClient.SubscriptionExistsAsync(EventBusConfig.DefaultTopicName, subscriptionName))
            {
                var subscriptionOptions = new CreateSubscriptionOptions(EventBusConfig.DefaultTopicName, subscriptionName)
                {
                    DefaultMessageTimeToLive = TimeSpan.FromDays(7),
                    MaxDeliveryCount = 10
                };

                // Rule oluştur
                var ruleOptions = new CreateRuleOptions
                {
                    Name = eventName,
                    Filter = new CorrelationRuleFilter { Subject = eventName }
                };

                await _administrationClient.CreateSubscriptionAsync(subscriptionOptions, ruleOptions);
                _logger.LogInformation("Created subscription: {SubscriptionName} for event: {EventName}", subscriptionName, eventName);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating subscription: {SubscriptionName}", subscriptionName);
            throw;
        }
    }

    private async Task CreateProcessorIfNotExistsAsync(string eventName)
    {
        string subscriptionName = GetSubName(eventName);
        
        if (_processors.ContainsKey(eventName))
            return;

        try
        {
            var client = new ServiceBusClient(EventBusConfig.EventBusConnectionString);
            var processorOptions = new ServiceBusProcessorOptions
            {
                MaxConcurrentCalls = 10,
                AutoCompleteMessages = false,
                MaxAutoLockRenewalDuration = TimeSpan.FromMinutes(5)
            };

            var processor = client.CreateProcessor(EventBusConfig.DefaultTopicName, subscriptionName, processorOptions);
            
            processor.ProcessMessageAsync += async args =>
            {
                try
                {
                    string eventName = args.Message.Subject ?? string.Empty;
                    string messageData = Encoding.UTF8.GetString(args.Message.Body.ToArray());

                    if (await ProcessEventAsync(ProcessEventName(eventName), messageData))
                    {
                        await args.CompleteMessageAsync(args.Message);
                        _logger.LogDebug("Message processed successfully: {EventName}", eventName);
                    }
                    else
                    {
                        _logger.LogWarning("Failed to process message: {EventName}", eventName);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing message: {EventName}", args.Message.Subject);
                    await args.AbandonMessageAsync(args.Message);
                }
            };

            processor.ProcessErrorAsync += async args =>
            {
                _logger.LogError(args.Exception, "Error in message processor for event: {EventName}", eventName);
                await Task.CompletedTask;
            };

            await processor.StartProcessingAsync();
            _processors[eventName] = processor;
            
            _logger.LogInformation("Started processor for event: {EventName}", eventName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating processor for event: {EventName}", eventName);
            throw;
        }
    }

    public override void Dispose()
    {
        DisposeAsync().GetAwaiter().GetResult();
    }

    public override async ValueTask DisposeAsync()
    {
        try
        {
            // Tüm processor'ları durdur
            foreach (var processor in _processors.Values)
            {
                await processor.StopProcessingAsync();
                await processor.DisposeAsync();
            }
            _processors.Clear();

            // Sender'ı dispose et
            if (_topicSender != null)
            {
                await _topicSender.DisposeAsync();
            }

            // Administration client'ı temizle
            _administrationClient = null!;

            await base.DisposeAsync();
            _logger.LogInformation("EventBusServiceBus disposed successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error disposing EventBusServiceBus");
            throw;
        }
    }
}