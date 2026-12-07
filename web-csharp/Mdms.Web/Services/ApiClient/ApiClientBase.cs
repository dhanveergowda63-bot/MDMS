using Mdms.Contracts.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Mdms.Web.Services.ApiClient;

/// <summary>
/// Shared GET, POST and PUT logic for the typed API clients. Turns network failures and
/// error statuses into <see cref="ApiException"/>s, so pages can show a controlled error.
/// The token is added by <see cref="BearerTokenHandler"/>.
/// </summary>
public abstract class ApiClientBase(HttpClient http, ILogger logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    protected async Task<T> GetAsync<T>(string path, QueryParams? query, CancellationToken ct)
    {
        string url = query is null ? path : path + query.ToQueryString();
        using var response = await SendAsync(HttpMethod.Get, url, null, ct);
        return await ReadAsync<T>(response, ct);
    }

    /// <summary>
    /// Saves with PUT. A 400 becomes <see cref="ApiValidationException"/> (errors per field)
    /// and a 409 becomes <see cref="ApiConflictException"/>, so forms can show them.
    /// </summary>
    protected async Task<T> PutAsync<T>(string path, object body, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Put, path, JsonContent.Create(body, options: Json), ct);
        return await ReadAsync<T>(response, ct);
    }

    /// <summary>PUT for endpoints that answer 204 No Content.</summary>
    protected async Task PutAsync(string path, object body, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Put, path, JsonContent.Create(body, options: Json), ct);
    }

    protected async Task<T> PostAsync<T>(string path, object body, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Post, path, JsonContent.Create(body, options: Json), ct);
        return await ReadAsync<T>(response, ct);
    }

    /// <summary>POST for endpoints that answer 204 No Content.</summary>
    protected async Task PostAsync(string path, object body, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Post, path, JsonContent.Create(body, options: Json), ct);
    }

    /// <summary>
    /// Uploads one file as multipart/form-data (field "file"). A 422 becomes
    /// <see cref="ApiUnprocessableException"/> carrying the response body.
    /// </summary>
    protected async Task<T> PostFileAsync<T>(string path, string fileName, byte[] bytes, string contentType, CancellationToken ct)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        var form = new MultipartFormDataContent { { file, "file", fileName } };
        using var response = await SendAsync(HttpMethod.Post, path, form, ct);
        return await ReadAsync<T>(response, ct);
    }

    protected async Task DeleteAsync(string path, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Delete, path, null, ct);
    }

    protected static async Task<IReadOnlyList<T>> ReadAllAsync<T>(Func<int, Task<PagedResult<T>>> load, CancellationToken ct)
    {
        var items = new List<T>();
        for (int page = 1; ; page++)
        {
            ct.ThrowIfCancellationRequested();
            var result = await load(page);
            items.AddRange(result.Items);
            if (result.Items.Count == 0 || items.Count >= result.TotalCount) return items;
        }
    }

    /// <summary>Sends the request; returns the response only when it succeeded, otherwise throws.</summary>
    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, HttpContent? content, CancellationToken ct)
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

        if (response.IsSuccessStatusCode) return response;

        using (response)
        {
            switch (response.StatusCode)
            {
                case HttpStatusCode.NotFound:
                    throw new ApiNotFoundException(url);
                case HttpStatusCode.Unauthorized:
                    throw new ApiUnauthorizedException();
                case HttpStatusCode.Forbidden:
                    logger.LogWarning("MDMS API refused {Method} {Path} for this role", method, url);
                    throw new ApiForbiddenException();
                case HttpStatusCode.TooManyRequests:
                    throw new ApiRateLimitedException();
                case HttpStatusCode.BadRequest when method != HttpMethod.Get:
                {
                    var problem = await ReadProblemAsync(response, ct);
                    throw new ApiValidationException(problem?.Errors ?? new Dictionary<string, string[]>());
                }
                case HttpStatusCode.UnprocessableEntity:
                    throw new ApiUnprocessableException(await response.Content.ReadAsStringAsync(ct));
                case HttpStatusCode.Conflict:
                {
                    var problem = await ReadProblemAsync(response, ct);
                    throw new ApiConflictException(problem?.Detail ?? problem?.Title ?? "This change conflicts with existing data.");
                }
                default:
                    logger.LogWarning("MDMS API returned {Status} for {Method} {Path}", (int)response.StatusCode, method, url);
                    throw new ApiException((int)response.StatusCode);
            }
        }
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(Json, ct)
                ?? throw new ApiException(502, "The MDMS API returned an empty response.");
        }
        catch (JsonException ex)
        {
            throw new ApiException(502, "The MDMS API returned an unreadable response.", ex);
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
