using Core.EventBus.Base;
using Core.EventBus.Base.Events;
using Newtonsoft.Json;
using Polly;
using Polly.Retry;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;
using System.Net.Sockets;
using System.Text;

namespace Core.EventBus.RabbitMQ;

public class EventBusRabbitMQ : BaseEventBus
{
    private readonly RabbitMQPersistentConnection persistentConnection;
    private readonly IConnectionFactory connectionFactory;
    private readonly IChannel consumerChannel;
    
    public EventBusRabbitMQ(EventBusConfig eventBusConfig, IServiceProvider serviceProvider) : base(eventBusConfig, serviceProvider)
    {
        if (eventBusConfig.Connection != null)
        {
            string connJson = JsonConvert.SerializeObject(EventBusConfig.Connection, new JsonSerializerSettings()
            {
                ReferenceLoopHandling = ReferenceLoopHandling.Ignore
            });

            connectionFactory = JsonConvert.DeserializeObject<ConnectionFactory>(connJson)!;
        }
        else
            connectionFactory = new ConnectionFactory();

        persistentConnection = new RabbitMQPersistentConnection(connectionFactory, eventBusConfig.ConnectionRetryCount);

        consumerChannel = CreateConsumerChannelAsync().GetAwaiter().GetResult();

        SubsManager.OnEventRemovedAsync += SubsManager_OnEventRemoved;
    }

    public override void Publish(IntegrationEvent @event)
    {
        PublishAsync(@event).GetAwaiter().GetResult();
    }

    public override async Task PublishAsync(IntegrationEvent @event)
    {
        if (!persistentConnection.IsConnected)
            await persistentConnection.TryConnectAsync();

        AsyncRetryPolicy policy = Policy.Handle<BrokerUnreachableException>()
            .Or<SocketException>()
            .WaitAndRetryAsync(EventBusConfig.ConnectionRetryCount, 
                retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)));

        string eventName = @event.GetType().Name;
        eventName = ProcessEventName(eventName);

        await consumerChannel.ExchangeDeclareAsync(exchange: EventBusConfig.DefaultTopicName, type: "direct");

        string message = JsonConvert.SerializeObject(@event);
        byte[] body = Encoding.UTF8.GetBytes(message);

        await policy.ExecuteAsync(async () =>
        {
            BasicProperties properties = new BasicProperties()
            {
                DeliveryMode = DeliveryModes.Persistent
            };

            //await consumerChannel.QueueDeclareAsync(queue: GetSubName(eventName),
            //    durable: true,
            //    exclusive: false,
            //    autoDelete: false,
            //    arguments: null);

            await consumerChannel.BasicPublishAsync(
                exchange: EventBusConfig.DefaultTopicName,
                routingKey: eventName,
                mandatory: true,
                basicProperties: properties,
                body: body);
        });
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
            if (!persistentConnection.IsConnected)
                await persistentConnection.TryConnectAsync();

            await consumerChannel.QueueDeclareAsync(queue: GetSubName(eventName),
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null);

            await consumerChannel.QueueBindAsync(queue: GetSubName(eventName),
                exchange: EventBusConfig.DefaultTopicName,
                routingKey: eventName);
        }

        SubsManager.AddSubscription<TIntegrationEvent, TIntegrationEventHandler>();
        await StartBasicConsumeAsync(eventName);
    }

    public override void UnSubscribe<TIntegrationEvent, TIntegrationEventHandler>()
    {
        SubsManager.RemoveSubscription<TIntegrationEvent, TIntegrationEventHandler>();
    }

    private async Task<IChannel> CreateConsumerChannelAsync()
    {
        if (!persistentConnection.IsConnected)
            await persistentConnection.TryConnectAsync();

        IChannel channel = persistentConnection.CreateModel();

        await channel.ExchangeDeclareAsync(exchange: EventBusConfig.DefaultTopicName, type: "direct");

        return channel;
    }

    private async Task StartBasicConsumeAsync(string eventName)
    {
        if (consumerChannel != null)
        {
            AsyncEventingBasicConsumer consumer = new AsyncEventingBasicConsumer(consumerChannel);

            consumer.ReceivedAsync += Consumer_ReceivedAsync;

            await consumerChannel.BasicConsumeAsync(
                queue: GetSubName(eventName),
                autoAck: false,
                consumer: consumer);
        }
    }

    private async Task Consumer_ReceivedAsync(object sender, BasicDeliverEventArgs eventArgs)
    {
        string eventName = eventArgs.RoutingKey;
        eventName = ProcessEventName(eventName);

        string message = Encoding.UTF8.GetString(eventArgs.Body.Span);

        try
        {
            await ProcessEvent(eventName, message);
        }
        catch (Exception)
        {
            // Log exception if needed
        }

        await consumerChannel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
    }
    private async void SubsManager_OnEventRemoved(object? sender, string eventName)
    {
        eventName = ProcessEventName(eventName);

        if (!persistentConnection.IsConnected)
            await persistentConnection.TryConnectAsync();

        await consumerChannel.QueueBindAsync(queue: eventName,
            exchange: EventBusConfig.DefaultTopicName,
            routingKey: eventName);

        if (SubsManager.IsEmpty)
            await consumerChannel.CloseAsync();
    }

    public override async Task UnSubscribeAsync<TIntegrationEvent, TIntegrationEventHandler>()
    {
        await SubsManager.RemoveSubscriptionAsync<TIntegrationEvent, TIntegrationEventHandler>();
    }
}
