using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using PartnerIntegration.Bff.Models;
using PartnerIntegration.Bff.Services;
using Xunit;

namespace PartnerIntegration.Bff.Tests.Services;

public sealed class PartnerVerificationServiceTests
{
    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly HttpResponseMessage _response;
        public StubHandler(HttpResponseMessage response) => _response = response;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(_response);
    }

    private static PartnerVerificationService CreateSut(HttpResponseMessage response)
    {
        var client = new HttpClient(new StubHandler(response))
        {
            BaseAddress = new Uri("http://verification.test")
        };
        return new PartnerVerificationService(client, NullLogger<PartnerVerificationService>.Instance);
    }

    [Fact]
    public async Task Returns_parsed_result_on_success()
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new PartnerVerificationResult
            {
                PartnerId = "P-1001",
                IsVerified = true,
                Status = "Active"
            })
        };
        var sut = CreateSut(response);

        var result = await sut.VerifyPartnerAsync("P-1001");

        result.PartnerId.Should().Be("P-1001");
        result.IsVerified.Should().BeTrue();
        result.Status.Should().Be("Active");
    }

    [Fact]
    public async Task Throws_on_non_success_status()
    {
        var response = new HttpResponseMessage(HttpStatusCode.InternalServerError);
        var sut = CreateSut(response);

        var act = async () => await sut.VerifyPartnerAsync("P-1001");

        await act.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public async Task Throws_PartnerVerificationException_on_empty_body()
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("null", System.Text.Encoding.UTF8, "application/json")
        };
        var sut = CreateSut(response);

        var act = async () => await sut.VerifyPartnerAsync("P-1001");

        await act.Should().ThrowAsync<PartnerVerificationException>();
    }
}
