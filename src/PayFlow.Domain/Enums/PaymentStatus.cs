namespace PayFlow.Domain.Enums;

public enum PaymentStatus
{
    Pending = 0,
    Authorized = 1,
    Settled = 2,
    PartiallyRefunded = 3,
    Refunded = 4,
    Voided = 5,
    Failed = 6
}
