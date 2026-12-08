namespace Mdms.Data.Entities;

/// One attempt to pay a bill, successful or not. A bill can have many failed
/// attempts but only one successful payment.
public class Payment
{
    public int PaymentId { get; set; }
    public int BillId { get; set; }
    public int CustomerId { get; set; }
    public decimal Amount { get; set; }

    /// One of <see cref="PaymentMethod"/>.
    public string Method { get; set; } = null!;

    /// One of <see cref="PaymentStatus"/>.
    public string Status { get; set; } = null!;

    public string? TransactionId { get; set; }

    /// Sent by the Pay screen; the same key twice returns the first result
    public string IdempotencyKey { get; set; } = null!;

    /// Why the gateway declined; null on success
    public string? FailureReason { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Bill Bill { get; set; } = null!;
    public User Customer { get; set; } = null!;
}