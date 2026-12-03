using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Mdms.Web.Services.ApiClient;

/// <summary>
/// Shared GET and PUT logic for the typed API clients. Turns network failures and
/// error statuses into <see cref="ApiException"/>s, so pages can show a controlled error.
/// </summary>
public abstract class ApiClientBase(HttpClient http, ILogger logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    protected Task<T> GetAsync<T>(string path, QueryParams? query, CancellationToken ct)
    {
        string url = query is null ? path : path + query.ToQueryString();
        return SendAsync<T>(HttpMethod.Get, url, null, ct);
    }

    /// <summary>
    /// Saves with PUT. A 400 becomes <see cref="ApiValidationException"/> (errors per field)
    /// and a 409 becomes <see cref="ApiConflictException"/>, so forms can show them.
    /// </summary>
    protected Task<T> PutAsync<T>(string path, object body, CancellationToken ct) =>
        SendAsync<T>(HttpMethod.Put, path, JsonContent.Create(body, options: Json), ct);

    private async Task<T> SendAsync<T>(HttpMethod method, string url, HttpContent? content, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, url) { Content = content };
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, ct);
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "MDMS API unreachable for {Method} {Path}", method, url);
            throw new ApiUnavailableException(ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "MDMS API timed out for {Method} {Path}", method, url);
            throw new ApiUnavailableException(ex);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                throw new ApiNotFoundException(url);
            }
            if (response.StatusCode == HttpStatusCode.BadRequest && method != HttpMethod.Get)
            {
                var problem = await ReadProblemAsync(response, ct);
                throw new ApiValidationException(problem?.Errors ?? new Dictionary<string, string[]>());
            }
            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                var problem = await ReadProblemAsync(response, ct);
                throw new ApiConflictException(problem?.Detail ?? "This change conflicts with existing data.");
            }
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("MDMS API returned {Status} for {Method} {Path}", (int)response.StatusCode, method, url);
                throw new ApiException((int)response.StatusCode);
            }
            return await response.Content.ReadFromJsonAsync<T>(Json, ct)
                ?? throw new ApiException(500, "The MDMS API returned an empty response.");
        }
    }

    private static async Task<ProblemBody?> ReadProblemAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<ProblemBody>(Json, ct);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // The parts of an RFC 9457 ProblemDetails response the forms need.
    private sealed record ProblemBody(string? Title, string? Detail, Dictionary<string, string[]>? Errors);
}
