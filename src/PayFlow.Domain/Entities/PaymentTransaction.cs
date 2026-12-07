using PayFlow.Domain.Enums;
using PayFlow.Domain.Exceptions;
using PayFlow.Domain.ValueObjects;

namespace PayFlow.Domain.Entities;

/// <summary>
/// Aggregate root enforcing valid payment lifecycle transitions across
/// authorization, settlement, void, and partial/full refunds.
/// </summary>
public sealed class PaymentTransaction
{
    public Guid Id { get; private set; }
    public string MerchantId { get; private set; } = string.Empty;
    public string MerchantOrderRef { get; private set; } = string.Empty;
    public string IdempotencyKey { get; private set; } = string.Empty;
    public decimal Amount { get; private set; }
    public decimal RefundedAmount { get; private set; }
    public string Currency { get; private set; } = string.Empty;
    public PaymentStatus Status { get; private set; }
    public string? AuthorizationCode { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private PaymentTransaction() { }

    public static PaymentTransaction CreateAuthorized(
        string merchantId,
        string merchantOrderRef,
        string idempotencyKey,
        Money money,
        string authorizationCode,
        DateTimeOffset nowUtc)
    {
        if (string.IsNullOrWhiteSpace(merchantId))
            throw new DomainException("INVALID_MERCHANT", "MerchantId is required.");
        if (string.IsNullOrWhiteSpace(merchantOrderRef))
            throw new DomainException("INVALID_ORDER_REF", "MerchantOrderRef is required.");
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            throw new DomainException("MISSING_IDEMPOTENCY_KEY", "IdempotencyKey is required.");

        return new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            MerchantId = merchantId.Trim(),
            MerchantOrderRef = merchantOrderRef.Trim(),
            IdempotencyKey = idempotencyKey.Trim(),
            Amount = money.Amount,
            RefundedAmount = 0m,
            Currency = money.Currency,
            Status = PaymentStatus.Authorized,
            AuthorizationCode = authorizationCode,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };
    }

    public void Settle(DateTimeOffset nowUtc)
    {
        if (Status != PaymentStatus.Authorized)
        {
            throw new DomainException(
                "INVALID_STATE_TRANSITION",
                $"Cannot settle transaction in status '{Status}'. Only Authorized transactions can be settled.");
        }

        Status = PaymentStatus.Settled;
        UpdatedAtUtc = nowUtc;
    }

    public void Void(DateTimeOffset nowUtc)
    {
        if (Status != PaymentStatus.Authorized)
        {
            throw new DomainException(
                "INVALID_STATE_TRANSITION",
                $"Cannot void transaction in status '{Status}'. Only unsettled Authorized transactions can be voided.");
        }

        Status = PaymentStatus.Voided;
        UpdatedAtUtc = nowUtc;
    }

    public void Refund(Money refundMoney, DateTimeOffset nowUtc)
    {
        if (Status is not (PaymentStatus.Settled or PaymentStatus.PartiallyRefunded))
        {
            throw new DomainException(
                "INVALID_STATE_TRANSITION",
                $"Cannot refund transaction in status '{Status}'. Transaction must be settled first.");
        }

        if (!string.Equals(Currency, refundMoney.Currency, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException(
                "CURRENCY_MISMATCH",
                $"Refund currency '{refundMoney.Currency}' does not match transaction currency '{Currency}'.");
        }

        var remainingRefundable = Amount - RefundedAmount;
        if (refundMoney.Amount > remainingRefundable)
        {
            throw new DomainException(
                "REFUND_EXCEEDS_BALANCE",
                $"Refund amount {refundMoney.Amount:F2} exceeds remaining refundable balance {remainingRefundable:F2}.");
        }

        RefundedAmount += refundMoney.Amount;
        Status = RefundedAmount == Amount ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded;
        UpdatedAtUtc = nowUtc;
    }
}
