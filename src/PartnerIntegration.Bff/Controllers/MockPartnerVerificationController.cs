using Microsoft.AspNetCore.Mvc;
using PartnerIntegration.Bff.Models;

namespace PartnerIntegration.Bff.Controllers;

/// <summary>
/// A dummy "Partner Verification API" living inside the same solution.
///
/// Per the exercise, it fails (throws <see cref="TimeoutException"/>) ~30% of the
/// time and returns a valid response ~70% of the time. This lets us exercise the
/// resilience/retry policy of <see cref="Services.PartnerVerificationService"/>.
/// </summary>
[ApiController]
[Route("api/v1/mock/partner-verification")]
public sealed class MockPartnerVerificationController : ControllerBase
{
    // 30% failure probability.
    private const double FailureProbability = 0.30;

    private readonly ILogger<MockPartnerVerificationController> _logger;

    public MockPartnerVerificationController(ILogger<MockPartnerVerificationController> logger)
    {
        _logger = logger;
    }

    [HttpGet("{partnerId}")]
    [ProducesResponseType(typeof(PartnerVerificationResult), StatusCodes.Status200OK)]
    public ActionResult<PartnerVerificationResult> Verify(string partnerId)
    {
        // Random.Shared is thread-safe (.NET 6+).
        if (Random.Shared.NextDouble() < FailureProbability)
        {
            _logger.LogWarning("Mock verification API simulating a timeout for {PartnerId}.", partnerId);
            throw new TimeoutException($"Simulated timeout while verifying partner '{partnerId}'.");
        }

        var result = new PartnerVerificationResult
        {
            PartnerId = partnerId,
            IsVerified = true,
            Status = "Active"
        };

        return Ok(result);
    }
}
