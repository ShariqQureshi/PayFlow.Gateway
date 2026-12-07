using PayFlow.Domain.Exceptions;

namespace PayFlow.Domain.ValueObjects;

/// <summary>
/// Immutable monetary amount paired with an ISO-4217 currency code.
/// </summary>
public readonly record struct Money
{
    public decimal Amount { get; }
    public string Currency { get; }

    public Money(decimal amount, string currency)
    {
        if (amount <= 0)
            throw new DomainException("INVALID_AMOUNT", "Monetary amount must be greater than zero.");

        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3)
            throw new DomainException("INVALID_CURRENCY", "Currency must be a 3-letter ISO-4217 code.");

        Amount = decimal.Round(amount, 2, MidpointRounding.ToEven);
        Currency = currency.Trim().ToUpperInvariant();
    }
}
