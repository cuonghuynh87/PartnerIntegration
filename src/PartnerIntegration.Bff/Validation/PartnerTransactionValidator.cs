using FluentValidation;
using PartnerIntegration.Bff.Models;

namespace PartnerIntegration.Bff.Validation;

/// <summary>
/// Validates an incoming <see cref="PartnerTransaction"/>.
/// Rules:
///  - All fields are required.
///  - Amount must be strictly greater than zero.
///  - Currency must be a supported ISO-4217 code.
///  - Timestamp must be present and not in the (far) future.
/// </summary>
public sealed class PartnerTransactionValidator : AbstractValidator<PartnerTransaction>
{
    // A small allow-list keeps the exercise self-contained. In production this
    // would likely be sourced from configuration or a reference-data service.
    private static readonly HashSet<string> SupportedCurrencies = new(StringComparer.OrdinalIgnoreCase)
    {
        "USD", "EUR", "GBP", "JPY", "AUD", "CAD", "CHF", "SGD", "VND"
    };

    public PartnerTransactionValidator()
    {
        RuleFor(x => x.PartnerId)
            .NotEmpty().WithMessage("PartnerId is required.");

        RuleFor(x => x.TransactionReference)
            .NotEmpty().WithMessage("TransactionReference is required.");

        RuleFor(x => x.Amount)
            .GreaterThan(0m).WithMessage("Amount must be greater than zero.");

        RuleFor(x => x.Currency)
            .NotEmpty().WithMessage("Currency is required.")
            .Must(BeAKnownCurrency).WithMessage("Currency must be a valid ISO-4217 code.");

        RuleFor(x => x.Timestamp)
            .NotEqual(default(DateTimeOffset)).WithMessage("Timestamp is required.")
            .Must(NotBeInTheFuture).WithMessage("Timestamp cannot be in the future.");
    }

    private static bool BeAKnownCurrency(string currency) =>
        !string.IsNullOrWhiteSpace(currency) && SupportedCurrencies.Contains(currency);

    // Allow a small clock-skew tolerance of five minutes.
    private static bool NotBeInTheFuture(DateTimeOffset timestamp) =>
        timestamp <= DateTimeOffset.UtcNow.AddMinutes(5);
}
