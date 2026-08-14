namespace PartnerIntegration.Bff.Configuration;

/// <summary>Strongly-typed RabbitMQ connection / topology settings.</summary>
public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string HostName { get; set; } = "localhost";

    public int Port { get; set; } = 5672;

    public string UserName { get; set; } = "guest";

    public string Password { get; set; } = "guest";

    public string QueueName { get; set; } = "partner-transactions";

    /// <summary>When true, the app uses the in-memory publisher instead of RabbitMQ (handy for tests/local runs).</summary>
    public bool UseInMemory { get; set; }
}
