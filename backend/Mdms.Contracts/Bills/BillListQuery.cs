using System.ComponentModel.DataAnnotations;
using Mdms.Contracts.Common;

namespace Mdms.Contracts.Bills;

public sealed class BillListQuery : PageQuery
{
    public int? CustomerId {get;set;}
    [AllowedValues(null, "Pending", "Paid", "Overdue")]
    public string? Status {get;set;}
    // "field" or "-field"; an unknown field falls back to the default order.
    [RegularExpression("^-?[A-Za-z]{1,40}$", ErrorMessage = "Sort must be a field name, optionally with a leading -.")]
    public string? Sort {get;set;}
}