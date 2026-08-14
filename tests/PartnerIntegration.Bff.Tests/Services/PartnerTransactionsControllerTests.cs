using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using PartnerIntegration.Bff.Controllers;
using PartnerIntegration.Bff.Messaging;
using PartnerIntegration.Bff.Models;
using PartnerIntegration.Bff.Services;
using PartnerIntegration.Bff.Validation;
using Xunit;

namespace PartnerIntegration.Bff.Tests.Services;

public sealed class PartnerTransactionsControllerTests
{
    private readonly Mock<IPartnerVerificationService> _verification = new();
    private readonly Mock<IMessagePublisher> _publisher = new();
    private readonly PartnerTransactionValidator _validator = new();

    private PartnerTransactionsController CreateSut() => new(
        _validator,
        _verification.Object,
        _publisher.Object,
        NullLogger<PartnerTransactionsController>.Instance);

    private static PartnerTransaction ValidTransaction() => new()
    {
        PartnerId = "P-1001",
        TransactionReference = "TXN-99823",
        Amount = 250.00m,
        Currency = "USD",
        Timestamp = DateTimeOffset.UtcNow.AddMinutes(-1)
    };

    [Fact]
    public async Task Valid_and_verified_transaction_is_accepted_and_published()
    {
        _verification
            .Setup(v => v.VerifyPartnerAsync("P-1001", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PartnerVerificationResult { PartnerId = "P-1001", IsVerified = true, Status = "Active" });

        var sut = CreateSut();

        var result = await sut.PostTransaction(ValidTransaction(), CancellationToken.None);

        result.Should().BeOfType<AcceptedResult>();
        _publisher.Verify(p => p.PublishAsync(It.IsAny<PartnerTransaction>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Invalid_payload_returns_validation_problem_and_does_not_publish()
    {
        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var invalid = ValidTransaction() with { Amount = 0m };

        var result = await sut.PostTransaction(invalid, CancellationToken.None);

        result.Should().BeOfType<ObjectResult>();
        ((ObjectResult)result).Value.Should().BeOfType<ValidationProblemDetails>();
        _publisher.Verify(p => p.PublishAsync(It.IsAny<PartnerTransaction>(), It.IsAny<CancellationToken>()), Times.Never);
        _verification.Verify(v => v.VerifyPartnerAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Unverified_partner_returns_422_and_does_not_publish()
    {
        _verification
            .Setup(v => v.VerifyPartnerAsync("P-1001", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PartnerVerificationResult { PartnerId = "P-1001", IsVerified = false, Status = "Suspended" });

        var sut = CreateSut();

        var result = await sut.PostTransaction(ValidTransaction(), CancellationToken.None);

        result.Should().BeOfType<UnprocessableEntityObjectResult>();
        _publisher.Verify(p => p.PublishAsync(It.IsAny<PartnerTransaction>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Verification_timeout_propagates_to_global_handler()
    {
        _verification
            .Setup(v => v.VerifyPartnerAsync("P-1001", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException("verification timed out"));

        var sut = CreateSut();

        var act = async () => await sut.PostTransaction(ValidTransaction(), CancellationToken.None);

        await act.Should().ThrowAsync<TimeoutException>();
        _publisher.Verify(p => p.PublishAsync(It.IsAny<PartnerTransaction>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
