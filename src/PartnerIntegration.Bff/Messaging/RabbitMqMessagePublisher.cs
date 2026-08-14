using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using PartnerIntegration.Bff.Configuration;
using RabbitMQ.Client;

namespace PartnerIntegration.Bff.Messaging;

/// <summary>
/// RabbitMQ implementation of <see cref="IMessagePublisher"/>.
///
/// A single connection/channel is created lazily and reused (RabbitMQ connections
/// are expensive; channels are cheap but here one is sufficient for the BFF).
/// The target queue is declared as durable so messages survive a broker restart,
/// and messages are published as persistent for at-least-once delivery semantics.
/// </summary>
public sealed class RabbitMqMessagePublisher : IMessagePublisher, IDisposable
{
    private readonly RabbitMqOptions _options;
    private readonly ILogger<RabbitMqMessagePublisher> _logger;
    private readonly Lazy<IConnection> _connection;
    private readonly Lazy<IModel> _channel;

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public RabbitMqMessagePublisher(
        IOptions<RabbitMqOptions> options,
        ILogger<RabbitMqMessagePublisher> logger)
    {
        _options = options.Value;
        _logger = logger;

        _connection = new Lazy<IConnection>(CreateConnection);
        _channel = new Lazy<IModel>(CreateChannel);
    }

    private IConnection CreateConnection()
    {
        var factory = new ConnectionFactory
        {
            HostName = _options.HostName,
            Port = _options.Port,
            UserName = _options.UserName,
            Password = _options.Password,
            DispatchConsumersAsync = false
        };

        _logger.LogInformation(
            "Opening RabbitMQ connection to {Host}:{Port}.", _options.HostName, _options.Port);

        return factory.CreateConnection();
    }

    private IModel CreateChannel()
    {
        var channel = _connection.Value.CreateModel();

        channel.QueueDeclare(
            queue: _options.QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        return channel;
    }

    public Task PublishAsync<T>(T message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var channel = _channel.Value;
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message, SerializerOptions));

        var properties = channel.CreateBasicProperties();
        properties.Persistent = true;              // survive broker restart
        properties.ContentType = "application/json";
        properties.MessageId = Guid.NewGuid().ToString("N");
        properties.Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds());

        channel.BasicPublish(
            exchange: string.Empty,               // default exchange -> routingKey == queue name
            routingKey: _options.QueueName,
            mandatory: false,
            basicProperties: properties,
            body: body);

        _logger.LogInformation(
            "Published message {MessageId} to queue {Queue}.", properties.MessageId, _options.QueueName);

        return Task.CompletedTask;
    }

    public void Dispose()
    {
        if (_channel.IsValueCreated)
        {
            _channel.Value.Dispose();
        }

        if (_connection.IsValueCreated)
        {
            _connection.Value.Dispose();
        }
    }
}
