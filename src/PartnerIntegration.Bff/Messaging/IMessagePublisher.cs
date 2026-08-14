namespace PartnerIntegration.Bff.Messaging;

/// <summary>
/// Abstraction for publishing a message to the broker.
/// Keeping this behind an interface lets us unit-test the pipeline without a
/// real broker and swap implementations (RabbitMQ, Azure Service Bus, etc.).
/// </summary>
public interface IMessagePublisher
{
    /// <summary>
    /// Serializes and publishes the payload to the configured queue/exchange.
    /// </summary>
    Task PublishAsync<T>(T message, CancellationToken cancellationToken = default);
}
