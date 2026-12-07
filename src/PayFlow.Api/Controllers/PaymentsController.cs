using Microsoft.AspNetCore.Mvc;
using PayFlow.Application.Contracts;
using PayFlow.Application.Services;
using PayFlow.Domain.Exceptions;

namespace PayFlow.Api.Controllers;

[ApiController]
[Route("api/v1/payments")]
public sealed class PaymentsController : ControllerBase
{
    private readonly PaymentGatewayService _gatewayService;

    public PaymentsController(PaymentGatewayService gatewayService)
    {
        _gatewayService = gatewayService;
    }

    [HttpPost("authorize")]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Authorize(
        [FromBody] AuthorizePaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _gatewayService.AuthorizeAsync(request, idempotencyKey ?? string.Empty, cancellationToken);
            return result.IsIdempotentReplay
                ? Ok(result)
                : CreatedAtAction(nameof(GetById), new { transactionId = result.TransactionId }, result);
        }
        catch (DomainException ex)
        {
            return BadRequest(new ProblemDetails { Title = ex.ErrorCode, Detail = ex.Message });
        }
    }

    [HttpPost("{transactionId:guid}/settle")]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Settle(Guid transactionId, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _gatewayService.SettleAsync(transactionId, cancellationToken));
        }
        catch (DomainException ex)
        {
            return ex.ErrorCode == "TRANSACTION_NOT_FOUND"
                ? NotFound(new ProblemDetails { Title = ex.ErrorCode, Detail = ex.Message })
                : BadRequest(new ProblemDetails { Title = ex.ErrorCode, Detail = ex.Message });
        }
    }

    [HttpPost("{transactionId:guid}/void")]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Void(Guid transactionId, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _gatewayService.VoidAsync(transactionId, cancellationToken));
        }
        catch (DomainException ex)
        {
            return ex.ErrorCode == "TRANSACTION_NOT_FOUND"
                ? NotFound(new ProblemDetails { Title = ex.ErrorCode, Detail = ex.Message })
                : BadRequest(new ProblemDetails { Title = ex.ErrorCode, Detail = ex.Message });
        }
    }

    [HttpPost("{transactionId:guid}/refund")]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Refund(
        Guid transactionId,
        [FromBody] RefundPaymentRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _gatewayService.RefundAsync(transactionId, request, cancellationToken));
        }
        catch (DomainException ex)
        {
            return ex.ErrorCode == "TRANSACTION_NOT_FOUND"
                ? NotFound(new ProblemDetails { Title = ex.ErrorCode, Detail = ex.Message })
                : BadRequest(new ProblemDetails { Title = ex.ErrorCode, Detail = ex.Message });
        }
    }

    [HttpGet("{transactionId:guid}")]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid transactionId, CancellationToken cancellationToken)
    {
        var result = await _gatewayService.GetByIdAsync(transactionId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }
}
