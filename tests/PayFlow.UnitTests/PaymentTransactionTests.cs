using NUnit.Framework;
using PayFlow.Domain.Entities;
using PayFlow.Domain.Enums;
using PayFlow.Domain.Exceptions;
using PayFlow.Domain.ValueObjects;

namespace PayFlow.UnitTests;

[TestFixture]
public sealed class PaymentTransactionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Test]
    public void Authorize_Then_Settle_Then_PartialAndFullRefund_TransitionsCorrectly()
    {
        var tx = PaymentTransaction.CreateAuthorized(
            "MERCH-001", "ORD-1001", "idem-1", new Money(150.00m, "usd"), "AUTH-1234", Now);

        Assert.That(tx.Status, Is.EqualTo(PaymentStatus.Authorized));
        Assert.That(tx.Currency, Is.EqualTo("USD"));

        tx.Settle(Now.AddMinutes(5));
        Assert.That(tx.Status, Is.EqualTo(PaymentStatus.Settled));

        tx.Refund(new Money(50.00m, "USD"), Now.AddMinutes(10));
        Assert.That(tx.Status, Is.EqualTo(PaymentStatus.PartiallyRefunded));
        Assert.That(tx.RefundedAmount, Is.EqualTo(50.00m));

        tx.Refund(new Money(100.00m, "USD"), Now.AddMinutes(15));
        Assert.That(tx.Status, Is.EqualTo(PaymentStatus.Refunded));
        Assert.That(tx.RefundedAmount, Is.EqualTo(150.00m));
    }

    [Test]
    public void Refund_UnsettledAuthorizedTransaction_ThrowsDomainException()
    {
        var tx = PaymentTransaction.CreateAuthorized(
            "MERCH-001", "ORD-1002", "idem-2", new Money(100.00m, "GBP"), "AUTH-5678", Now);

        var ex = Assert.Throws<DomainException>(() => tx.Refund(new Money(50.00m, "GBP"), Now.AddMinutes(1)));
        Assert.That(ex!.ErrorCode, Is.EqualTo("INVALID_STATE_TRANSITION"));
    }

    [Test]
    public void Refund_ExceedingRemainingBalance_ThrowsDomainException()
    {
        var tx = PaymentTransaction.CreateAuthorized(
            "MERCH-001", "ORD-1003", "idem-3", new Money(100.00m, "EUR"), "AUTH-9999", Now);
        tx.Settle(Now.AddMinutes(1));

        var ex = Assert.Throws<DomainException>(() => tx.Refund(new Money(101.00m, "EUR"), Now.AddMinutes(2)));
        Assert.That(ex!.ErrorCode, Is.EqualTo("REFUND_EXCEEDS_BALANCE"));
    }

    [Test]
    public void Refund_WithMismatchedCurrency_ThrowsDomainException()
    {
        var tx = PaymentTransaction.CreateAuthorized(
            "MERCH-001", "ORD-1004", "idem-4", new Money(100.00m, "GBP"), "AUTH-0001", Now);
        tx.Settle(Now.AddMinutes(1));

        var ex = Assert.Throws<DomainException>(() => tx.Refund(new Money(10.00m, "USD"), Now.AddMinutes(2)));
        Assert.That(ex!.ErrorCode, Is.EqualTo("CURRENCY_MISMATCH"));
    }
}
