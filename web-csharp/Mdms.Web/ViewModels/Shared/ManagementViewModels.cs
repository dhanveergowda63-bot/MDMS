using Mdms.Contracts.Alerts;
using Mdms.Contracts.Common;
using Mdms.Contracts.Meters;
using Mdms.Contracts.Users;
using Mdms.Contracts.Zones;

namespace Mdms.Web.ViewModels.Shared;

public sealed record StatusConfirmationViewModel(string Workspace, string Entity, IReadOnlyList<int> Ids,
    string Status, string Label, ZoneImpactDto? Impact)
{
    public bool Activating => Status == "Active";
    public string ListPath => $"/{Workspace}/{Entity}";
}

public sealed record ManagedMeterViewModel(string Workspace, MeterDto Meter, UserDto Owner,
    IReadOnlyList<MeterDto> OwnerMeters, IReadOnlyList<AlertDto> Alerts, TimeChartViewModel Usage);

public sealed record ManagedUserViewModel(string Workspace, UserDto Account, PagedResult<MeterDto>? Meters, bool CanEdit);
