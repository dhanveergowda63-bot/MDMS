using System.Globalization;
using Microsoft.Extensions.Options;

namespace Mdms.Api.Features.Payments;

public sealed record GatewayResult(bool Success, string TransactionId, string? FailureReason);

/// Charges money. Only the mock exists; a real gateway (Razorpay test mode) would be another implementation.
public interface IPaymentGateway
{
    Task<GatewayResult> ChargeAsync(decimal amount, string method, string? testOutcome, CancellationToken ct);
}

public sealed class PaymentGatewayOptions
{
    public const string SectionName = "PaymentGateway";

    /// Chance (0 to 1) that a payment succeeds when nothing is forced.
    public double SuccessRate { get; set; } = 0.8;

    /// "success" or "failure" forces the result (for the demo); empty = random.
    public string? ForceOutcome { get; set; }

    /// Lets the pay page choose the outcome (TestOutcome). Development only.
    public bool AllowTestOutcome { get; set; }
}

/// A fake bank: waits 1 to 2 seconds, then succeeds or fails and returns a transaction ID.
/// No real money and no card details are ever involved.
public sealed class MockPaymentGateway(
    IOptionsMonitor<PaymentGatewayOptions> options,
    ILogger<MockPaymentGateway> logger) : IPaymentGateway
{
    public async Task<GatewayResult> ChargeAsync(decimal amount, string method, string? testOutcome, CancellationToken ct)
    {
        await Task.Delay(Random.Shared.Next(1000, 2000), ct);

        PaymentGatewayOptions o = options.CurrentValue;
        string? forced = o.AllowTestOutcome && testOutcome is not null ? testOutcome : o.ForceOutcome;
        bool success = forced?.Trim().ToLowerInvariant() switch
        {
            "success" => true,
            "failure" => false,
            _ => Random.Shared.NextDouble() < o.SuccessRate,
        };

        string transactionId = "TXN" + Random.Shared.Next(10_000_000, 100_000_000).ToString(CultureInfo.InvariantCulture);
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Mock gateway {Result} {TransactionId} ({Method}) for {Amount}",
                success ? "approved" : "declined", transactionId, method, amount);
        }

        return success
            ? new GatewayResult(true, transactionId, null)
            : new GatewayResult(false, transactionId, "The bank declined the payment. No money was taken.");
    }
}