using PayFlow.Application.Contracts;

namespace PayFlow.Application.Abstractions;

public interface IIdempotencyStore
{
    Task<PaymentResponse?> GetCachedResponseAsync(string cacheKey, CancellationToken cancellationToken = default);
    Task SetCachedResponseAsync(string cacheKey, PaymentResponse response, TimeSpan ttl, CancellationToken cancellationToken = default);
}
