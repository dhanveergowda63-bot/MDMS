using Mdms.Contracts.MeterCommands;

namespace Mdms.Web.Services.ApiClient;

/// <summary>/api/v1/meter-commands: send one command to many meters and follow its progress.</summary>
public sealed class MeterCommandsApiClient(HttpClient http, ILogger<MeterCommandsApiClient> logger) : ApiClientBase(http, logger)
{
    /// <summary>Saves the request and queues one command per meter; returns the new request.</summary>
    public Task<BulkCommandSummaryDto> CreateAsync(CreateBulkCommandRequest request, CancellationToken ct = default) =>
        PostAsync<BulkCommandSummaryDto>("api/v1/meter-commands/bulk", request, ct);

    public Task<BulkCommandSummaryDto> GetAsync(int id, CancellationToken ct = default) =>
        GetAsync<BulkCommandSummaryDto>($"api/v1/meter-commands/{id}", null, ct);

    public Task<IReadOnlyList<MeterCommandDto>> CommandsAsync(int id, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<MeterCommandDto>>($"api/v1/meter-commands/{id}/commands", null, ct);
}