using Mdms.Contracts.Common;
using Mdms.Contracts.MeterCommands;
using Mdms.Contracts.Meters;

namespace Mdms.Web.ViewModels.Shared;

/// The "send a command" page: one page of active meters to tick, and the chosen command.
public sealed record MeterCommandFormViewModel(
    string Workspace, PagedResult<MeterDto> Meters, string? Search, CreateBulkCommandRequest Request);

/// The status page of one bulk request.
public sealed record MeterCommandStatusViewModel(
    string Workspace, BulkCommandSummaryDto Summary, IReadOnlyList<MeterCommandDto> Commands);

public static class CommandTypes
{
    public static readonly (string Value, string Label)[] All = [("Ping", "Ping meter"), ("LatestReading", "Request latest reading")];

    public static string Label(string value) => All.FirstOrDefault(t => t.Value == value).Label ?? value;
}
