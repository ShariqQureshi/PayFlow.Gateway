using PayFlow.Domain.Enums;

namespace PayFlow.Application.Contracts;

public sealed record AuthorizePaymentRequest(
    string MerchantId,
    string MerchantOrderRef,
    decimal Amount,
    string Currency);

public sealed record RefundPaymentRequest(
    decimal Amount,
    string Currency);

public sealed record PaymentResponse(
    Guid TransactionId,
    string MerchantId,
    string MerchantOrderRef,
    decimal Amount,
    decimal RefundedAmount,
    string Currency,
    PaymentStatus Status,
    string? AuthorizationCode,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    bool IsIdempotentReplay = false);

public sealed record PaymentLifecycleEvent(
    Guid EventId,
    Guid TransactionId,
    string MerchantId,
    string EventType,
    decimal Amount,
    string Currency,
    PaymentStatus Status,
    DateTimeOffset OccurredAtUtc);
