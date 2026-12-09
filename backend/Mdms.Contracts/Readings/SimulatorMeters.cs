using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Readings;

public sealed class SimulatorMetersQuery : IValidatableObject
{
    public const int MaxFilters = 25;
    public const int MaxPageSize = 200;
    public const int MaxMeterNumberLength = 20;

    [Range(0, int.MaxValue)]
    public int AfterMeterId { get; init; }

    [Range(1, MaxPageSize)]
    public int Limit { get; init; } = 100;

    public int[] MeterId { get; init; } = [];
    public string[] MeterNumber { get; init; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (MeterId.Length + MeterNumber.Length > MaxFilters)
            yield return new ValidationResult($"Specify at most {MaxFilters} meter filters per request.");
        if (MeterId.Any(id => id <= 0))
            yield return new ValidationResult("Meter IDs must be positive.", [nameof(MeterId)]);
        if (MeterNumber.Any(number => string.IsNullOrWhiteSpace(number) || number.Trim().Length > MaxMeterNumberLength))
            yield return new ValidationResult($"Meter numbers must contain 1 to {MaxMeterNumberLength} characters.", [nameof(MeterNumber)]);
    }
}

public sealed record SimulatorMeter(
    int MeterId, string MeterNumber, string TariffCategory, decimal? LatestRegisterKwh, DateTimeOffset? LatestReadAt);

public sealed record SimulatorMetersPage(IReadOnlyList<SimulatorMeter> Meters, int? NextAfterMeterId);
