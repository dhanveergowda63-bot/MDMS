using Mdms.Contracts.Bills;
using Mdms.Contracts.Common;
using Mdms.Contracts.Meters;
using Mdms.Contracts.Notifications;
using Mdms.Contracts.Payments;
using Mdms.Contracts.Users;
using Mdms.Web.ViewModels.Shared;

namespace Mdms.Web.ViewModels.EndUser;

public sealed record DashboardViewModel(
    UserDto Customer,
    IReadOnlyList<MeterDto> Meters,
    IReadOnlyList<StatCardViewModel> Cards,
    BarChartViewModel UsageChart,
    IReadOnlyList<BillDto> RecentBills);

public sealed record BillsViewModel(PagedResult<BillDto> Bills, string? Status, string? Sort);

public sealed record BillDetailsViewModel(BillDetailsDto Details, IReadOnlyList<StatCardViewModel> Cards);

public sealed record PayBillViewModel(BillDto Bill, string IdempotencyKey);

public sealed record PaymentsViewModel(IReadOnlyList<PaymentDto> Payments);

public sealed record MeterDataViewModel(
    IReadOnlyList<BillDto> Months,
    IReadOnlyList<MeterDto> Meters,
    int? MeterId,
    TimeChartViewModel? Usage,
    BillDetailsDto? Selected,
    IReadOnlyList<StatCardViewModel> Cards);

public sealed record AlertsViewModel(PagedResult<NotificationDto> Notifications, bool UnreadOnly, int UnreadCount,
    PagedResult<Mdms.Contracts.Alerts.AlertDto>? MeterAlerts);
