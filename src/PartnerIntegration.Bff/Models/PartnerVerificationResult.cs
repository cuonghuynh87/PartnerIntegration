namespace PartnerIntegration.Bff.Models;

/// <summary>
/// Result returned by the (mock) Partner Verification API.
/// </summary>
public sealed record PartnerVerificationResult
{
    public string PartnerId { get; init; } = string.Empty;

    public bool IsVerified { get; init; }

    public string Status { get; init; } = string.Empty;
}
