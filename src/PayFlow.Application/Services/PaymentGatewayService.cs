using PayFlow.Application.Abstractions;
using PayFlow.Application.Contracts;
using PayFlow.Domain.Entities;
using PayFlow.Domain.Exceptions;
using PayFlow.Domain.ValueObjects;

namespace PayFlow.Application.Services;

/// <summary>
/// Orchestrates idempotent payment authorization, settlement, voiding, and refunds
/// using Redis for fast replay protection and a Transactional Outbox for reliable events.
/// </summary>
public sealed class PaymentGatewayService
{
    private static readonly TimeSpan IdempotencyTtl = TimeSpan.FromHours(24);

    private readonly IPaymentRepository _repository;
    private readonly IIdempotencyStore _idempotencyStore;
    private readonly TimeProvider _timeProvider;

    public PaymentGatewayService(
        IPaymentRepository repository,
        IIdempotencyStore idempotencyStore,
        TimeProvider? timeProvider = null)
    {
        _repository = repository;
        _idempotencyStore = idempotencyStore;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<PaymentResponse> AuthorizeAsync(
        AuthorizePaymentRequest request,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            throw new DomainException("MISSING_IDEMPOTENCY_KEY", "Idempotency-Key header is required.");

        var cacheKey = BuildIdempotencyCacheKey(request.MerchantId, idempotencyKey);

        var cached = await _idempotencyStore.GetCachedResponseAsync(cacheKey, cancellationToken);
        if (cached is not null)
            return cached with { IsIdempotentReplay = true };

        // Fallback to durable DB check in case Redis cache expired or evicted early.
        var existing = await _repository.GetByIdempotencyKeyAsync(request.MerchantId, idempotencyKey, cancellationToken);
        if (existing is not null)
        {
            var replay = MapToResponse(existing, isReplay: true);
            await _idempotencyStore.SetCachedResponseAsync(cacheKey, replay, IdempotencyTtl, cancellationToken);
            return replay;
        }

        var now = _timeProvider.GetUtcNow();
        var money = new Money(request.Amount, request.Currency);
        var authCode = $"AUTH-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";

        var transaction = PaymentTransaction.CreateAuthorized(
            request.MerchantId,
            request.MerchantOrderRef,
            idempotencyKey,
            money,
            authCode,
            now);

        var outbox = OutboxMessage.Create(
            "payment.authorized",
            new PaymentLifecycleEvent(
                Guid.NewGuid(),
                transaction.Id,
                transaction.MerchantId,
                "payment.authorized",
                transaction.Amount,
                transaction.Currency,
                transaction.Status,
                now),
            now);

        await _repository.AddWithOutboxAsync(transaction, outbox, cancellationToken);

        var response = MapToResponse(transaction, isReplay: false);
        await _idempotencyStore.SetCachedResponseAsync(cacheKey, response, IdempotencyTtl, cancellationToken);
        return response;
    }

    public async Task<PaymentResponse> SettleAsync(Guid transactionId, CancellationToken cancellationToken = default)
    {
        var transaction = await GetRequiredTransactionAsync(transactionId, cancellationToken);
        var now = _timeProvider.GetUtcNow();

        transaction.Settle(now);

        var outbox = OutboxMessage.Create(
            "payment.settled",
            new PaymentLifecycleEvent(
                Guid.NewGuid(),
                transaction.Id,
                transaction.MerchantId,
                "payment.settled",
                transaction.Amount,
                transaction.Currency,
                transaction.Status,
                now),
            now);

        await _repository.UpdateWithOutboxAsync(transaction, outbox, cancellationToken);
        return MapToResponse(transaction, isReplay: false);
    }

    public async Task<PaymentResponse> VoidAsync(Guid transactionId, CancellationToken cancellationToken = default)
    {
        var transaction = await GetRequiredTransactionAsync(transactionId, cancellationToken);
        var now = _timeProvider.GetUtcNow();

        transaction.Void(now);

        var outbox = OutboxMessage.Create(
            "payment.voided",
            new PaymentLifecycleEvent(
                Guid.NewGuid(),
                transaction.Id,
                transaction.MerchantId,
                "payment.voided",
                transaction.Amount,
                transaction.Currency,
                transaction.Status,
                now),
            now);

        await _repository.UpdateWithOutboxAsync(transaction, outbox, cancellationToken);
        return MapToResponse(transaction, isReplay: false);
    }

    public async Task<PaymentResponse> RefundAsync(
        Guid transactionId,
        RefundPaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        var transaction = await GetRequiredTransactionAsync(transactionId, cancellationToken);
        var now = _timeProvider.GetUtcNow();
        var refundMoney = new Money(request.Amount, request.Currency);

        transaction.Refund(refundMoney, now);

        var outbox = OutboxMessage.Create(
            "payment.refunded",
            new PaymentLifecycleEvent(
                Guid.NewGuid(),
                transaction.Id,
                transaction.MerchantId,
                "payment.refunded",
                refundMoney.Amount,
                refundMoney.Currency,
                transaction.Status,
                now),
            now);

        await _repository.UpdateWithOutboxAsync(transaction, outbox, cancellationToken);
        return MapToResponse(transaction, isReplay: false);
    }

    public async Task<PaymentResponse?> GetByIdAsync(Guid transactionId, CancellationToken cancellationToken = default)
    {
        var transaction = await _repository.GetByIdAsync(transactionId, cancellationToken);
        return transaction is null ? null : MapToResponse(transaction, isReplay: false);
    }

    private async Task<PaymentTransaction> GetRequiredTransactionAsync(Guid transactionId, CancellationToken cancellationToken)
    {
        return await _repository.GetByIdAsync(transactionId, cancellationToken)
            ?? throw new DomainException("TRANSACTION_NOT_FOUND", $"Transaction '{transactionId}' was not found.");
    }

    private static string BuildIdempotencyCacheKey(string merchantId, string idempotencyKey)
        => $"payflow:idem:{merchantId.Trim().ToLowerInvariant()}:{idempotencyKey.Trim()}";

    private static PaymentResponse MapToResponse(PaymentTransaction tx, bool isReplay) => new(
        tx.Id,
        tx.MerchantId,
        tx.MerchantOrderRef,
        tx.Amount,
        tx.RefundedAmount,
        tx.Currency,
        tx.Status,
        tx.AuthorizationCode,
        tx.CreatedAtUtc,
        tx.UpdatedAtUtc,
        isReplay);
}
