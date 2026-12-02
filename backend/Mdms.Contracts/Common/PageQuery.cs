using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Common;

/// <summary>Paging parameters shared by every list endpoint (?page=1&pageSize=20).</summary>

public class PageQuery
{
    [Range(1, 10_000)]
    public int Page {get;init;} = 1;
    [Range(1, 100)]
    public int PageSize {get;init;} = 20;
}