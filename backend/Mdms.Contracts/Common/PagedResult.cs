namespace Mdms.Contracts.Common;

///<summary>One page of a list endpoint.</summary>
 
 
public sealed record PagedResult<T>(
    IReadOnlyList<T> Items, 
    int Page, 
    int PageSize, 
    int TotalCount);