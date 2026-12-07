using PayFlow.Domain.Entities;

namespace PayFlow.Application.Abstractions;

public interface IPaymentRepository
{
    Task<PaymentTransaction?> GetByIdAsync(Guid transactionId, CancellationToken cancellationToken = default);
    Task<PaymentTransaction?> GetByIdempotencyKeyAsync(string merchantId, string idempotencyKey, CancellationToken cancellationToken = default);
    Task AddWithOutboxAsync(PaymentTransaction transaction, OutboxMessage outboxMessage, CancellationToken cancellationToken = default);
    Task UpdateWithOutboxAsync(PaymentTransaction transaction, OutboxMessage outboxMessage, CancellationToken cancellationToken = default);
}
