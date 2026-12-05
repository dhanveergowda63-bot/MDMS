using System.ComponentModel.DataAnnotations;
using Mdms.Contracts.Meters;
using Mdms.Contracts.Users;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace Mdms.Web.ViewModels.Shared;

public sealed class MeterFormViewModel
{
    public string? MeterNumber { get; set; }
    public string OwnerMode { get; set; } = "Existing";
    public int? OwnerId { get; set; }
    public string? CustomerReceipt { get; set; }

    [ValidateNever]
    public CreateCustomerRequest Customer { get; set; } = new();

    [Required, MinLength(5), MaxLength(120)]
    public string Address { get; set; } = "";

    [Required, RegularExpression("^(Domestic|Commercial|Industrial)$")]
    public string TariffCategory { get; set; } = "";

    [Required]
    public DateOnly? InstalledOn { get; set; }

    [Range(-90.0, 90.0)]
    public decimal? Latitude { get; set; }

    [Range(-180.0, 180.0)]
    public decimal? Longitude { get; set; }

    [BindNever] public MeterDto? Meter { get; set; }
    [BindNever] public UserDto? SavedCustomer { get; set; }
    [BindNever] public string? OwnerLoadError { get; set; }
    [BindNever] public IReadOnlyList<UserDto> Owners { get; set; } = [];
    [BindNever] public decimal? ZoneLatitude { get; set; }
    [BindNever] public decimal? ZoneLongitude { get; set; }

    public CreateMeterRequest CreateRequest(int ownerId) => new()
    {
        MeterNumber = MeterNumber!, OwnerId = ownerId, Address = Address, TariffCategory = TariffCategory,
        InstalledOn = InstalledOn, Latitude = Latitude, Longitude = Longitude
    };

    public UpdateMeterRequest UpdateRequest() => new()
    {
        OwnerId = OwnerId, Address = Address, TariffCategory = TariffCategory,
        InstalledOn = InstalledOn, Latitude = Latitude, Longitude = Longitude
    };
}
