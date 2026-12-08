using Mdms.Api.Features.Payments;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Mdms.Tests.Payments;

// Each case waits the mock bank's 1-2 seconds, so the whole class takes a few seconds.
public class MockPaymentGatewayTests
{
    [Theory]
    // The pay page's choice wins over ForceOutcome when the demo switch is on.
    [InlineData(true, "Failure", "Success", 0.5, false)]
    [InlineData(true, "Success", "Failure", 0.5, true)]
    // Switch off: the pay page's choice is ignored and ForceOutcome decides.
    [InlineData(false, "Success", "Failure", 0.5, false)]
    // ForceOutcome alone, in any letter case.
    [InlineData(false, null, "success", 0.5, true)]
    // Nothing forced: SuccessRate decides (0 never succeeds, 1 always does).
    [InlineData(true, null, null, 0.0, false)]
    [InlineData(true, null, null, 1.0, true)]
    public async Task Outcome_follows_the_test_choice_then_ForceOutcome_then_SuccessRate(
        bool allowTestOutcome, string? testOutcome, string? forceOutcome, double successRate, bool expected)
    {
        var options = new PaymentGatewayOptions
        {
            AllowTestOutcome = allowTestOutcome,
            ForceOutcome = forceOutcome,
            SuccessRate = successRate,
        };
        var gateway = new MockPaymentGateway(new FixedOptions(options), NullLogger<MockPaymentGateway>.Instance);

        GatewayResult result = await gateway.ChargeAsync(100m, "UPI", testOutcome, CancellationToken.None);

        Assert.Equal(expected, result.Success);
        Assert.StartsWith("TXN", result.TransactionId);
        Assert.Equal(expected, result.FailureReason is null);
    }

    private sealed class FixedOptions(PaymentGatewayOptions value) : IOptionsMonitor<PaymentGatewayOptions>
    {
        public PaymentGatewayOptions CurrentValue => value;
        public PaymentGatewayOptions Get(string? name) => value;
        public IDisposable? OnChange(Action<PaymentGatewayOptions, string?> listener) => null;
    }
}
