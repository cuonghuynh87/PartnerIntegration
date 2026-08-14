using System.Collections.Concurrent;
using System.Text.Json;

namespace PartnerIntegration.Bff.Messaging;

/// <summary>
/// A broker-less <see cref="IMessagePublisher"/> used when RabbitMq:UseInMemory is true
/// (local development without Docker, and integration tests). Published messages are
/// captured in an in-memory queue that tests can assert against.
/// </summary>
public sealed class InMemoryMessagePublisher : IMessagePublisher
{
    private readonly ILogger<InMemoryMessagePublisher> _logger;

    /// <summary>Serialized payloads that have been "published", in order.</summary>
    public ConcurrentQueue<string> PublishedMessages { get; } = new();

    public InMemoryMessagePublisher(ILogger<InMemoryMessagePublisher> logger)
    {
        _logger = logger;
    }

    public Task PublishAsync<T>(T message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var payload = JsonSerializer.Serialize(message, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        PublishedMessages.Enqueue(payload);

        _logger.LogInformation("[InMemory] Captured message: {Payload}", payload);
        return Task.CompletedTask;
    }
}
