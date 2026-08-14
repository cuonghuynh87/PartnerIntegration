namespace PartnerIntegration.Bff.Models;

/// <summary>
/// Incoming transaction payload posted by a third-party partner.
/// </summary>
public sealed record PartnerTransaction
{
    /// <summary>Unique identifier of the partner submitting the transaction (e.g. "P-1001").</summary>
    public string PartnerId { get; init; } = string.Empty;

    /// <summary>Partner-side reference for idempotency / reconciliation (e.g. "TXN-99823").</summary>
    public string TransactionReference { get; init; } = string.Empty;

    /// <summary>Monetary amount. Must be strictly greater than zero.</summary>
    public decimal Amount { get; init; }

    /// <summary>ISO-4217 currency code (e.g. "USD").</summary>
    public string Currency { get; init; } = string.Empty;

    /// <summary>UTC timestamp of when the transaction occurred on the partner side.</summary>
    public DateTimeOffset Timestamp { get; init; }
}
