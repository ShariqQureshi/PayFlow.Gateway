using Microsoft.EntityFrameworkCore;
using PayFlow.Application.Abstractions;
using PayFlow.Domain.Entities;

namespace PayFlow.Infrastructure.Persistence;

public sealed class EfPaymentRepository : IPaymentRepository
{
    private readonly PayFlowDbContext _dbContext;

    public EfPaymentRepository(PayFlowDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<PaymentTransaction?> GetByIdAsync(Guid transactionId, CancellationToken cancellationToken = default)
        => _dbContext.Transactions.FirstOrDefaultAsync(x => x.Id == transactionId, cancellationToken);

    public Task<PaymentTransaction?> GetByIdempotencyKeyAsync(
        string merchantId,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
        => _dbContext.Transactions.FirstOrDefaultAsync(
            x => x.MerchantId == merchantId && x.IdempotencyKey == idempotencyKey,
            cancellationToken);

    public async Task AddWithOutboxAsync(
        PaymentTransaction transaction,
        OutboxMessage outboxMessage,
        CancellationToken cancellationToken = default)
    {
        _dbContext.Transactions.Add(transaction);
        _dbContext.OutboxMessages.Add(outboxMessage);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateWithOutboxAsync(
        PaymentTransaction transaction,
        OutboxMessage outboxMessage,
        CancellationToken cancellationToken = default)
    {
        _dbContext.Transactions.Update(transaction);
        _dbContext.OutboxMessages.Add(outboxMessage);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
