using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Payments;

/// POST /api/v1/bills/{id}/payments
public sealed class PayBillRequest
{
    /// UPI, Card or NetBanking.
    [Required, MaxLength(20)]
    public string Method { get; set; } = string.Empty;

    /// A new random value (e.g. a GUID) each time the Pay screen opens, and a new one for Retry.
    /// Sending the same key again returns the first result instead of paying twice.

    [Required, MaxLength(64)]
    public string IdempotencyKey { get; set; } = string.Empty;

    /// Demo only: "Success" or "Failure" decides the mock bank's answer.
    /// Refused with 400 unless PaymentGateway:AllowTestOutcome is on.
    [AllowedValues(null, "Success", "Failure")]
    public string? TestOutcome { get; set; }
}

/// One payment attempt, as returned by Pay and by the payment history.
public sealed record PaymentDto
{
    public int Id { get; init; }
    public int BillId { get; init; }
    public DateOnly BillMonth { get; init; }
    public decimal Amount { get; init; }
    public string Method { get; init; } = string.Empty;

    /// Success or Failed.
    public string Status { get; init; } = string.Empty;

    public string? TransactionId { get; init; }

    /// Why it failed, to show the user; null on success.
    public string? Message { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
}