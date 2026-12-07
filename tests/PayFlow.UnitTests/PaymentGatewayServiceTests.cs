using Moq;
using NUnit.Framework;
using PayFlow.Application.Abstractions;
using PayFlow.Application.Contracts;
using PayFlow.Application.Services;
using PayFlow.Domain.Entities;
using PayFlow.Domain.Enums;
using PayFlow.Domain.Exceptions;

namespace PayFlow.UnitTests;

[TestFixture]
public sealed class PaymentGatewayServiceTests
{
    private Mock<IPaymentRepository> _repositoryMock = null!;
    private Mock<IIdempotencyStore> _idempotencyMock = null!;
    private PaymentGatewayService _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _repositoryMock = new Mock<IPaymentRepository>();
        _idempotencyMock = new Mock<IIdempotencyStore>();
        _sut = new PaymentGatewayService(_repositoryMock.Object, _idempotencyMock.Object);
    }

    [Test]
    public async Task AuthorizeAsync_NewRequest_PersistsTransactionWithOutboxAndCachesResponse()
    {
        var request = new AuthorizePaymentRequest("MERCH-1", "ORD-99", 250.00m, "GBP");
        PaymentTransaction? savedTx = null;
        OutboxMessage? savedOutbox = null;

        _repositoryMock
            .Setup(x => x.AddWithOutboxAsync(It.IsAny<PaymentTransaction>(), It.IsAny<OutboxMessage>(), It.IsAny<CancellationToken>()))
            .Callback<PaymentTransaction, OutboxMessage, CancellationToken>((tx, outbox, _) =>
            {
                savedTx = tx;
                savedOutbox = outbox;
            })
            .Returns(Task.CompletedTask);

        var result = await _sut.AuthorizeAsync(request, "idem-key-123");

        Assert.That(result.IsIdempotentReplay, Is.False);
        Assert.That(result.Status, Is.EqualTo(PaymentStatus.Authorized));
        Assert.That(result.Amount, Is.EqualTo(250.00m));
        Assert.That(savedTx, Is.Not.Null);
        Assert.That(savedOutbox, Is.Not.Null);
        Assert.That(savedOutbox!.EventType, Is.EqualTo("payment.authorized"));

        _idempotencyMock.Verify(
            x => x.SetCachedResponseAsync(
                "payflow:idem:merch-1:idem-key-123",
                It.IsAny<PaymentResponse>(),
                It.IsAny<TimeSpan>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task AuthorizeAsync_DuplicateRedisHit_ReturnsReplayWithoutTouchingDatabase()
    {
        var cached = new PaymentResponse(
            Guid.NewGuid(), "MERCH-1", "ORD-99", 250.00m, 0m, "GBP",
            PaymentStatus.Authorized, "AUTH-ABCD1234", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);

        _idempotencyMock
            .Setup(x => x.GetCachedResponseAsync("payflow:idem:merch-1:dup-key", It.IsAny<CancellationToken>()))
            .ReturnsAsync(cached);

        var result = await _sut.AuthorizeAsync(
            new AuthorizePaymentRequest("MERCH-1", "ORD-99", 250.00m, "GBP"),
            "dup-key");

        Assert.That(result.IsIdempotentReplay, Is.True);
        Assert.That(result.TransactionId, Is.EqualTo(cached.TransactionId));
        _repositoryMock.Verify(
            x => x.AddWithOutboxAsync(It.IsAny<PaymentTransaction>(), It.IsAny<OutboxMessage>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    public void AuthorizeAsync_MissingIdempotencyKey_ThrowsDomainException()
    {
        var ex = Assert.ThrowsAsync<DomainException>(() =>
            _sut.AuthorizeAsync(new AuthorizePaymentRequest("MERCH-1", "ORD-1", 10m, "USD"), "  "));

        Assert.That(ex!.ErrorCode, Is.EqualTo("MISSING_IDEMPOTENCY_KEY"));
    }
}
