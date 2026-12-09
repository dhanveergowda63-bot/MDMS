using Mdms.Contracts.Payments;

namespace Mdms.Web.Services.ApiClient;

/// Pay a bill (mock gateway) and the signed-in customer's payment history.
public sealed class PaymentsApiClient(HttpClient http, ILogger<PaymentsApiClient> logger) : ApiClientBase(http, logger)
{
    /// The same idempotency key sent twice returns the first result instead of paying twice. 409 = already paid.
    public Task<PaymentDto> PayAsync(int billId, string method, string idempotencyKey, CancellationToken ct = default) =>
        PostAsync<PaymentDto>($"api/v1/bills/{billId}/payments",
            new PayBillRequest { Method = method, IdempotencyKey = idempotencyKey }, ct);

    /// Every payment attempt of the signed-in customer, newest first.
    public Task<IReadOnlyList<PaymentDto>> ListMineAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PaymentDto>>("api/v1/me/payments", null, ct);
}