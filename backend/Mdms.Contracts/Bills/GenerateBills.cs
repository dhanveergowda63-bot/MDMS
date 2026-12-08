using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Bills;

public sealed class GenerateBillsRequest
{
    [Range(2000,2100)]
    public int Year {get;init;}
    [Range(1, 12)]
    public int Month {get;init;}
}

public sealed class GenerateBillsResult
{
    public int Created {get;init;}
    public int Skipped {get;init;}
}