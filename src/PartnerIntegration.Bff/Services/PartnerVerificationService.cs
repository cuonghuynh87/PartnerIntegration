using System.Net.Http.Json;
using PartnerIntegration.Bff.Models;

namespace PartnerIntegration.Bff.Services;

/// <summary>
/// HTTP client that calls the mock Partner Verification API.
///
/// The resilience strategy (retry + timeout + circuit breaker) is attached to the
/// underlying <see cref="HttpClient"/> via <c>AddStandardResilienceHandler</c> in
/// <c>Program.cs</c>, so this class stays focused on the request/response shape.
/// </summary>
public sealed class PartnerVerificationService : IPartnerVerificationService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<PartnerVerificationService> _logger;

    public PartnerVerificationService(HttpClient httpClient, ILogger<PartnerVerificationService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<PartnerVerificationResult> VerifyPartnerAsync(
        string partnerId,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Verifying partner {PartnerId} against verification API.", partnerId);

        var response = await _httpClient.GetAsync(
            $"api/v1/mock/partner-verification/{partnerId}",
            cancellationToken);

        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<PartnerVerificationResult>(
            cancellationToken: cancellationToken);

        if (result is null)
        {
            throw new PartnerVerificationException(
                $"Verification API returned an empty body for partner '{partnerId}'.");
        }

        _logger.LogInformation(
            "Partner {PartnerId} verification result: {IsVerified} ({Status}).",
            partnerId, result.IsVerified, result.Status);

        return result;
    }
}

/// <summary>Raised when the partner verification call cannot be completed meaningfully.</summary>
public sealed class PartnerVerificationException : Exception
{
    public PartnerVerificationException(string message) : base(message) { }

    public PartnerVerificationException(string message, Exception inner) : base(message, inner) { }
}
