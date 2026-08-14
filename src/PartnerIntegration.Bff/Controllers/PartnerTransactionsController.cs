using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PartnerIntegration.Bff.Messaging;
using PartnerIntegration.Bff.Models;
using PartnerIntegration.Bff.Services;

namespace PartnerIntegration.Bff.Controllers;

/// <summary>
/// Public BFF endpoint that ingests partner transactions, validates and enriches
/// them, then reliably queues them for downstream legacy processing.
/// </summary>
[ApiController]
[Route("api/v1/partner")]
[Authorize] // secured with JWT bearer; see Program.cs and README "Security" section
public sealed class PartnerTransactionsController : ControllerBase
{
    private readonly IValidator<PartnerTransaction> _validator;
    private readonly IPartnerVerificationService _verificationService;
    private readonly IMessagePublisher _publisher;
    private readonly ILogger<PartnerTransactionsController> _logger;

    public PartnerTransactionsController(
        IValidator<PartnerTransaction> validator,
        IPartnerVerificationService verificationService,
        IMessagePublisher publisher,
        ILogger<PartnerTransactionsController> logger)
    {
        _validator = validator;
        _verificationService = verificationService;
        _publisher = publisher;
        _logger = logger;
    }

    /// <summary>
    /// Accepts a partner transaction, verifies the partner, and enqueues the payload.
    /// </summary>
    /// <response code="202">Transaction is valid, partner verified, message queued.</response>
    /// <response code="400">Payload failed validation.</response>
    /// <response code="401">Missing or invalid bearer token.</response>
    /// <response code="422">Partner is known but not verified/active.</response>
    /// <response code="502">Partner verification failed.</response>
    /// <response code="504">Partner verification timed out after retries.</response>
    [HttpPost("transactions")]
    [ProducesResponseType(typeof(TransactionAcceptedResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> PostTransaction(
        [FromBody] PartnerTransaction transaction,
        CancellationToken cancellationToken)
    {
        // 1. Validate payload.
        var validation = await _validator.ValidateAsync(transaction, cancellationToken);
        if (!validation.IsValid)
        {
            validation.AddToModelState(ModelState);
            return ValidationProblem(ModelState);
        }

        // 2. Verify the partner (resilient call; TimeoutException surfaces to the
        //    global handler as 504 if all retries are exhausted).
        var verification = await _verificationService.VerifyPartnerAsync(
            transaction.PartnerId, cancellationToken);

        if (!verification.IsVerified)
        {
            _logger.LogWarning(
                "Rejecting transaction {Reference}: partner {PartnerId} is not verified ({Status}).",
                transaction.TransactionReference, transaction.PartnerId, verification.Status);

            return UnprocessableEntity(new ProblemDetails
            {
                Status = StatusCodes.Status422UnprocessableEntity,
                Title = "Partner is not verified.",
                Detail = $"Partner '{transaction.PartnerId}' is not active or could not be verified."
            });
        }

        // 3. Publish to the broker for downstream processing.
        await _publisher.PublishAsync(transaction, cancellationToken);

        _logger.LogInformation(
            "Transaction {Reference} from partner {PartnerId} accepted and queued.",
            transaction.TransactionReference, transaction.PartnerId);

        var response = new TransactionAcceptedResponse
        {
            TransactionReference = transaction.TransactionReference,
            Status = "Accepted",
            ReceivedAtUtc = DateTimeOffset.UtcNow
        };

        return Accepted(response);
    }
}
