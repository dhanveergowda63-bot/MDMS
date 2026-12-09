using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Mdms.Contracts.Readings;

namespace Mdms.Simulator;

internal sealed class SimulatorApiException(string message) : Exception(message);

internal sealed class ReadingApiClient(HttpClient http, TimeProvider clock, TextWriter log)
{
    private const string DiscoveryPath = "api/v1/readings/simulator/meters";
    private const string IngestPath = "api/v1/readings/ingest";
    private const int MaxAttempts = 3;
    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromMinutes(1);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
    };

    public async Task<IReadOnlyList<SimulatorMeter>> DiscoverAsync(SimulatorOptions options, CancellationToken ct)
    {
        if (!options.AllMeters)
        {
            var selected = await FindMetersAsync(options.MeterIds, options.MeterNumbers, ct);
            return selected.Values.OrderBy(meter => meter.MeterId).ToArray();
        }

        var meters = new List<SimulatorMeter>();
        int after = 0;
        while (meters.Count < options.MaxMeters)
        {
            int limit = Math.Min(SimulatorMetersQuery.MaxPageSize, options.MaxMeters - meters.Count);
            var page = await GetPageAsync(after, limit, [], [], ct);
            meters.AddRange(page.Meters);
            if (page.NextAfterMeterId is not { } next) break;
            if (meters.Count == options.MaxMeters)
            {
                if (!options.DryRun)
                    throw new SimulatorApiException($"Active meter inventory exceeds --max-meters ({options.MaxMeters}). All-meter live simulation stopped before submitting this inventory.");
                log.WriteLine($"Inventory exceeds --max-meters ({options.MaxMeters}); dry-run previews only the first {options.MaxMeters} active meters.");
                break;
            }
            after = next;
        }
        return meters;
    }

    public async Task<Dictionary<int, SimulatorMeter>> FindMetersAsync(int[] ids, string[] numbers, CancellationToken ct)
    {
        var meters = new Dictionary<int, SimulatorMeter>();
        foreach (var group in ids.Chunk(SimulatorMetersQuery.MaxFilters))
        {
            var page = await GetPageAsync(0, group.Length, group, [], ct);
            foreach (var meter in page.Meters) meters[meter.MeterId] = meter;
        }
        foreach (var group in numbers.Chunk(SimulatorMetersQuery.MaxFilters))
        {
            var page = await GetPageAsync(0, group.Length, [], group, ct);
            foreach (var meter in page.Meters) meters[meter.MeterId] = meter;
        }
        return meters;
    }

    public Task<IngestReadingsResult> IngestAsync(IngestReading[] readings, CancellationToken ct)
    {
        // Retain the exact wire payload across retries, including timestamps and decimal values.
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(new IngestReadingsRequest { Readings = readings }, Json);
        return SendAsync<IngestReadingsResult>(HttpMethod.Post, IngestPath, "Reading submission", payload,
            result => ValidateResult(result, readings), ct);
    }

    private Task<SimulatorMetersPage> GetPageAsync(int after, int limit, int[] ids, string[] numbers, CancellationToken ct)
    {
        string path = FormattableString.Invariant($"{DiscoveryPath}?afterMeterId={after}&limit={limit}");
        path += string.Concat(ids.Select(id => "&meterId=" + id.ToString(CultureInfo.InvariantCulture)));
        path += string.Concat(numbers.Select(number => "&meterNumber=" + Uri.EscapeDataString(number)));
        return SendAsync<SimulatorMetersPage>(HttpMethod.Get, path, "Meter discovery", null,
            page => ValidatePage(page, after, limit, ids, numbers), ct);
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string path, string operation, byte[]? payload,
        Func<T, T> validate, CancellationToken ct) where T : class
    {
        for (int attempt = 1; ; attempt++)
        {
            string failure;
            TimeSpan? retryAfter = null;
            try
            {
                using var request = new HttpRequestMessage(method, path);
                if (payload is not null)
                {
                    request.Content = new ByteArrayContent(payload);
                    request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                }
                using var response = await http.SendAsync(request, ct);
                if (response.IsSuccessStatusCode)
                {
                    byte[] responseBody = await response.Content.ReadAsByteArrayAsync(ct);
                    var result = JsonSerializer.Deserialize<T>(responseBody, Json)
                        ?? throw new JsonException("Missing response data.");
                    return validate(result);
                }

                int status = (int)response.StatusCode;
                if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                    throw new SimulatorApiException($"{operation} was unauthorized (HTTP {status}). Check Simulator__ApiKey on the client and API.");
                if (status is >= 300 and < 400)
                    throw new SimulatorApiException($"{operation} received a redirect (HTTP {status}). Set --api-url to the API's final origin.");
                if (status is not (408 or 429 or >= 500))
                    throw new SimulatorApiException($"{operation} failed (HTTP {status}).");

                failure = $"HTTP {status}";
                retryAfter = response.Headers.RetryAfter?.Delta;
                if (response.Headers.RetryAfter?.Date is { } retryDate)
                    retryAfter = retryDate - clock.GetUtcNow();
            }
            catch (HttpRequestException)
            {
                failure = "connection or response failure";
            }
            catch (IOException)
            {
                failure = "incomplete response";
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                failure = "request timeout";
            }
            catch (JsonException)
            {
                failure = "invalid response body";
            }

            ct.ThrowIfCancellationRequested();
            if (attempt >= MaxAttempts || retryAfter > MaxRetryDelay)
                throw new SimulatorApiException($"{operation} stopped after {attempt} attempt(s) ({failure}). Any unconfirmed readings must be reconciled by restarting from discovery.");

            var delay = TimeSpan.FromSeconds(attempt);
            if (retryAfter is { } serverDelay && serverDelay > delay) delay = serverDelay;
            log.WriteLine($"{operation} attempt {attempt}/{MaxAttempts} failed ({failure}). Retrying in {delay.TotalSeconds:0.##} s.");
            await Task.Delay(delay, clock, ct);
        }
    }

    private static SimulatorMetersPage ValidatePage(SimulatorMetersPage page, int after, int limit, int[] ids, string[] numbers)
    {
        if (page.Meters is null || page.Meters.Count > limit)
            throw new JsonException("Invalid meter page size.");

        int previousId = after;
        foreach (var meter in page.Meters)
        {
            if (meter is null || meter.MeterId <= previousId || string.IsNullOrWhiteSpace(meter.MeterNumber) ||
                meter.MeterNumber.Any(char.IsControl) || meter.LatestRegisterKwh.HasValue != meter.LatestReadAt.HasValue ||
                meter.LatestRegisterKwh is < 0m or > ReadingGenerator.MaxRegisterKwh ||
                (meter.LatestRegisterKwh is { } register && decimal.Round(register, 3) != register) ||
                ((ids.Length > 0 || numbers.Length > 0) && !ids.Contains(meter.MeterId) && !numbers.Contains(meter.MeterNumber, StringComparer.OrdinalIgnoreCase)))
            {
                throw new JsonException("Invalid meter discovery result.");
            }
            previousId = meter.MeterId;
        }
        if (page.NextAfterMeterId is { } next && (page.Meters.Count != limit || next != previousId))
            throw new JsonException("Invalid meter discovery cursor.");
        return page;
    }

    private static IngestReadingsResult ValidateResult(IngestReadingsResult result, IngestReading[] readings)
    {
        if (result.Received != readings.Length || result.Results is null || result.Results.Count != readings.Length)
            throw new JsonException("Invalid ingestion batch size.");

        var ordered = new IngestReadingResult[readings.Length];
        foreach (var item in result.Results)
        {
            if (item is null || item.Index < 0 || item.Index >= ordered.Length || ordered[item.Index] is not null ||
                item.MeterId != readings[item.Index].MeterId || item.ReadAt != readings[item.Index].ReadAt ||
                !Enum.IsDefined(item.Status))
            {
                throw new JsonException("Invalid ingestion item result.");
            }
            ordered[item.Index] = item;
        }
        if (ordered.Count(item => item.Status == IngestReadingStatus.Accepted) != result.Accepted ||
            ordered.Count(item => item.Status == IngestReadingStatus.Skipped) != result.Skipped ||
            ordered.Count(item => item.Status == IngestReadingStatus.Rejected) != result.Rejected)
        {
            throw new JsonException("Ingestion result counts do not match.");
        }
        return result with { Results = ordered };
    }
}
