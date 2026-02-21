using Polly;
using Polly.Retry;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using System.Net.Sockets;

namespace Core.EventBus.RabbitMQ;

public class RabbitMQPersistentConnection(IConnectionFactory connectionFactory, int retryCount = 5) : IDisposable
{
    private IConnection? connection;
    private readonly object lockObject = new();
    private bool disposed;
    
    public bool IsConnected => connection != null && connection.IsOpen;

    public IChannel CreateModel()
    {
        if (connection == null)
            throw new InvalidOperationException("Connection is not established");
        return connection.CreateChannelAsync().GetAwaiter().GetResult();
    }

    public async Task<bool> TryConnectAsync()
    {
        lock (lockObject)
        {
            if (disposed) return false;
        }

        AsyncRetryPolicy policy = Policy.Handle<SocketException>()
            .Or<BrokerUnreachableException>()
            .WaitAndRetryAsync(retryCount, retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)));

        try
        {
            await policy.ExecuteAsync(async () =>
            {
                lock (lockObject)
                {
                    if (disposed) return;
                }
                
                connection = await connectionFactory.CreateConnectionAsync();
            });

            if (IsConnected)
            {
                return true;
            }
        }
        catch (Exception)
        {
            // Log exception if needed
        }

        return false;
    }

    public void Dispose()
    {
        if (disposed) return;

        lock (lockObject)
        {
            if (disposed) return;
            disposed = true;
        }

        try
        {
            connection?.Dispose();
        }
        catch
        {
            // suppress dispose exceptions
        }
    }
}
