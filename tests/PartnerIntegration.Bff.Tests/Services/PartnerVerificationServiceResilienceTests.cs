using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using PartnerIntegration.Bff.Models;
using PartnerIntegration.Bff.Services;
using Polly;
using Xunit;

namespace PartnerIntegration.Bff.Tests.Services;

/// <summary>
/// Verifies that the resilience pipeline attached to the verification HttpClient
/// retries transient <see cref="TimeoutException"/> failures and ultimately
/// succeeds (or surfaces the failure once retries are exhausted).
/// </summary>
public sealed class PartnerVerificationServiceResilienceTests
{
    /// <summary>
    /// Primary handler stub that fails the first <c>failuresBeforeSuccess</c> calls
    /// with a <see cref="TimeoutException"/>, then returns a verified result.
    /// </summary>
    private sealed class FlakyHandler : HttpMessageHandler
    {
        private readonly int _failuresBeforeSuccess;
        public int CallCount { get; private set; }

        public FlakyHandler(int failuresBeforeSuccess) => _failuresBeforeSuccess = failuresBeforeSuccess;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            if (CallCount <= _failuresBeforeSuccess)
            {
                throw new TimeoutException($"Simulated timeout #{CallCount}.");
            }

            var body = new PartnerVerificationResult
            {
                PartnerId = "P-1001",
                IsVerified = true,
                Status = "Active"
            };

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(body)
            };
        }
    }

    private static ServiceProvider BuildProvider(FlakyHandler handler, int maxRetries)
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddHttpClient<IPartnerVerificationService, PartnerVerificationService>(client =>
            {
                client.BaseAddress = new Uri("http://verification.test");
            })
            .ConfigurePrimaryHttpMessageHandler(() => handler)
            .AddResilienceHandler("test-pipeline", pipeline =>
            {
                pipeline.AddRetry(new HttpRetryStrategyOptions
                {
                    MaxRetryAttempts = maxRetries,
                    Delay = TimeSpan.FromMilliseconds(1),
                    BackoffType = DelayBackoffType.Constant,
                    ShouldHandle = args => ValueTask.FromResult(
                        args.Outcome.Exception is TimeoutException)
                });
            });

        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task Retries_transient_timeouts_then_succeeds()
    {
        // Fails twice, succeeds on the third attempt.
        var handler = new FlakyHandler(failuresBeforeSuccess: 2);
        await using var provider = BuildProvider(handler, maxRetries: 3);
        var sut = provider.GetRequiredService<IPartnerVerificationService>();

        var result = await sut.VerifyPartnerAsync("P-1001");

        result.IsVerified.Should().BeTrue();
        handler.CallCount.Should().Be(3); // 1 initial + 2 retries
    }

    [Fact]
    public async Task Surfaces_failure_when_all_retries_exhausted()
    {
        // Always fails; more failures than retry budget.
        var handler = new FlakyHandler(failuresBeforeSuccess: 10);
        await using var provider = BuildProvider(handler, maxRetries: 3);
        var sut = provider.GetRequiredService<IPartnerVerificationService>();

        var act = async () => await sut.VerifyPartnerAsync("P-1001");

        await act.Should().ThrowAsync<TimeoutException>();
        handler.CallCount.Should().Be(4); // 1 initial + 3 retries
    }
}
