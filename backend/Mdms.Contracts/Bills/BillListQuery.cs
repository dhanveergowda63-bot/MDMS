using System.ComponentModel.DataAnnotations;
using Mdms.Contracts.Common;

namespace Mdms.Contracts.Bills;

public sealed class BillListQuery : PageQuery
{
    public int? CustomerId {get;set;}
    [AllowedValues(null, "Pending", "Paid", "Overdue")]
    public string? Status {get;set;}
    [AllowedValues(null, "-month", "month", "-paidOn")]
    public string? Sort {get;set;}
}