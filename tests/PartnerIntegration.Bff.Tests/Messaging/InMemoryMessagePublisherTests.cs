using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using PartnerIntegration.Bff.Messaging;
using PartnerIntegration.Bff.Models;
using Xunit;

namespace PartnerIntegration.Bff.Tests.Messaging;

public sealed class InMemoryMessagePublisherTests
{
    [Fact]
    public async Task Publish_captures_serialized_message()
    {
        var sut = new InMemoryMessagePublisher(NullLogger<InMemoryMessagePublisher>.Instance);
        var tx = new PartnerTransaction
        {
            PartnerId = "P-1001",
            TransactionReference = "TXN-1",
            Amount = 10m,
            Currency = "USD",
            Timestamp = DateTimeOffset.UtcNow
        };

        await sut.PublishAsync(tx);

        sut.PublishedMessages.Should().HaveCount(1);
        sut.PublishedMessages.TryPeek(out var payload).Should().BeTrue();
        payload.Should().Contain("P-1001").And.Contain("TXN-1");
    }

    [Fact]
    public async Task Publish_respects_cancellation()
    {
        var sut = new InMemoryMessagePublisher(NullLogger<InMemoryMessagePublisher>.Instance);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = async () => await sut.PublishAsync("x", cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
