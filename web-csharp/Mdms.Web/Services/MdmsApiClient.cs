using System.Net.Http.Json;
using System.Text.Json;

namespace Mdms.Web.Services;

public sealed class MdmsApiClient(HttpClient http)
{
    public async Task<JsonElement?> GetAsync(string endpoint, CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync(endpoint, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
    }
}
