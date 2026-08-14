namespace PartnerIntegration.Bff.Models;

/// <summary>
/// Response body returned to the caller when a transaction is accepted and queued.
/// </summary>
public sealed record TransactionAcceptedResponse
{
    public string TransactionReference { get; init; } = string.Empty;

    public string Status { get; init; } = "Accepted";

    public DateTimeOffset ReceivedAtUtc { get; init; } = DateTimeOffset.UtcNow;
}
