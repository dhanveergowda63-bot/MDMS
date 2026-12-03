using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Mdms.Web.Services.ApiClient;

/// <summary>
/// Shared GET logic for the typed API clients. Turns network failures and error
/// statuses into <see cref="ApiException"/>s, so pages can show a controlled error.
/// </summary>
public abstract class ApiClientBase(HttpClient http, ILogger logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    protected async Task<T> GetAsync<T>(string path, QueryParams? query, CancellationToken ct)
    {
        string url = query is null ? path : path + query.ToQueryString();
        HttpResponseMessage response;
        try
        {
            response = await http.GetAsync(url, ct);
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "MDMS API unreachable for GET {Path}", path);
            throw new ApiUnavailableException(ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "MDMS API timed out for GET {Path}", path);
            throw new ApiUnavailableException(ex);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                throw new ApiNotFoundException(path);
            }
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("MDMS API returned {Status} for GET {Path}", (int)response.StatusCode, path);
                throw new ApiException((int)response.StatusCode);
            }
            return await response.Content.ReadFromJsonAsync<T>(Json, ct)
                ?? throw new ApiException(500, "The MDMS API returned an empty response.");
        }
    }
}
