namespace Mdms.Api.Features.Bills;

public sealed class TariffSlab
{
    public decimal? UpToUnits {get;set;}
    public decimal Rate {get;set;}
}

public sealed class TariffOptions
{
    public const string SectionName = "Tariff";
    public List<TariffSlab> Slabs {get;set;} = [];
    public decimal FixedCharge {get;set;}
    public decimal TaxRate {get;set;}
    public decimal LateFee {get;set;}
    public int DueDay {get;set;}


    public bool IsValid()
    {
        if(Slabs.Count == 0 || Slabs[^1].UpToUnits is not null)
        {
            return false;
        }
        decimal previous = 0;

        for(int i = 0; i < Slabs.Count - 1; i++)
        {
            if(Slabs[i].UpToUnits is not decimal limit || limit <= previous)
            {
                return false;
            }
            previous = limit;
        }

        return Slabs.All(s => s.Rate > 0)
            && FixedCharge >= 0
            && TaxRate is >= 0m and < 1m
            && LateFee >= 0
            && DueDay is >= 1 and <= 28;
    }
}