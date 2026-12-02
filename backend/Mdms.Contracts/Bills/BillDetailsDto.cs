namespace Mdms.Contracts.Bills;

public sealed record BillDetailsDto
{
    public BillDto Bill {get;init;} = new BillDto();
    public IReadOnlyList<BillDayDto> Days {get;init;} = [];
}