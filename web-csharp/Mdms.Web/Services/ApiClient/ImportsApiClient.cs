using System.Text.Json;
using Mdms.Contracts.Imports;

namespace Mdms.Web.Services.ApiClient;

/// <summary>POST /api/v1/imports/{customers|meters}[/preview] (zone admin, own zone).</summary>
public sealed class ImportsApiClient(HttpClient http, ILogger<ImportsApiClient> logger) : ApiClientBase(http, logger)
{
    public static readonly string[] Kinds = ["customers", "meters"];

    /// <summary>Saved (Result) or refused with row errors (Rejected); nothing is saved when refused.</summary>
    public sealed record CommitResponse(ImportResultDto? Result, ImportPreviewDto? Rejected);

    public Task<ImportPreviewDto> PreviewAsync(string kind, string fileName, byte[] csv, CancellationToken ct) =>
        PostFileAsync<ImportPreviewDto>($"api/v1/imports/{Kind(kind)}/preview", fileName, csv, "text/csv", ct);

    public async Task<CommitResponse> CommitAsync(string kind, string fileName, byte[] csv, CancellationToken ct)
    {
        try
        {
            return new(await PostFileAsync<ImportResultDto>($"api/v1/imports/{Kind(kind)}", fileName, csv, "text/csv", ct), null);
        }
        catch (ApiUnprocessableException ex)
        {
            return new(null, JsonSerializer.Deserialize<ImportPreviewDto>(ex.Body, JsonSerializerOptions.Web));
        }
    }

    private static string Kind(string kind) =>
        Kinds.Contains(kind) ? kind : throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown import kind.");
}
