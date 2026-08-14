using FluentAssertions;
using PartnerIntegration.Bff.Models;
using PartnerIntegration.Bff.Validation;
using Xunit;

namespace PartnerIntegration.Bff.Tests.Validation;

public sealed class PartnerTransactionValidatorTests
{
    private readonly PartnerTransactionValidator _validator = new();

    private static PartnerTransaction ValidTransaction() => new()
    {
        PartnerId = "P-1001",
        TransactionReference = "TXN-99823",
        Amount = 250.00m,
        Currency = "USD",
        Timestamp = DateTimeOffset.UtcNow.AddMinutes(-1)
    };

    [Fact]
    public void Valid_transaction_passes_validation()
    {
        var result = _validator.Validate(ValidTransaction());
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.01)]
    [InlineData(-100)]
    public void Amount_must_be_greater_than_zero(decimal amount)
    {
        var tx = ValidTransaction() with { Amount = amount };

        var result = _validator.Validate(tx);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(PartnerTransaction.Amount));
    }

    [Theory]
    [InlineData("")]
    [InlineData("US")]
    [InlineData("DOLLAR")]
    [InlineData("XyZ")]
    public void Currency_must_be_a_known_iso_code(string currency)
    {
        var tx = ValidTransaction() with { Currency = currency };

        var result = _validator.Validate(tx);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(PartnerTransaction.Currency));
    }

    [Theory]
    [InlineData("usd")]
    [InlineData("EUR")]
    [InlineData("gbp")]
    public void Currency_check_is_case_insensitive(string currency)
    {
        var tx = ValidTransaction() with { Currency = currency };
        _validator.Validate(tx).IsValid.Should().BeTrue();
    }

    [Fact]
    public void PartnerId_is_required()
    {
        var tx = ValidTransaction() with { PartnerId = "" };

        var result = _validator.Validate(tx);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(PartnerTransaction.PartnerId));
    }

    [Fact]
    public void TransactionReference_is_required()
    {
        var tx = ValidTransaction() with { TransactionReference = "" };

        var result = _validator.Validate(tx);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(PartnerTransaction.TransactionReference));
    }

    [Fact]
    public void Missing_timestamp_fails()
    {
        var tx = ValidTransaction() with { Timestamp = default };

        var result = _validator.Validate(tx);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(PartnerTransaction.Timestamp));
    }

    [Fact]
    public void Far_future_timestamp_fails()
    {
        var tx = ValidTransaction() with { Timestamp = DateTimeOffset.UtcNow.AddHours(1) };

        var result = _validator.Validate(tx);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(PartnerTransaction.Timestamp));
    }
}
