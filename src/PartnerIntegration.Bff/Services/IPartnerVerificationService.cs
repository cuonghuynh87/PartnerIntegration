using PartnerIntegration.Bff.Models;

namespace PartnerIntegration.Bff.Services;

/// <summary>
/// Abstraction over the (external) Partner Verification API.
/// </summary>
public interface IPartnerVerificationService
{
    /// <summary>
    /// Verifies that the supplied partner is known and active.
    /// Implementations are expected to be resilient (retries, timeouts).
    /// </summary>
    Task<PartnerVerificationResult> VerifyPartnerAsync(string partnerId, CancellationToken cancellationToken = default);
}
