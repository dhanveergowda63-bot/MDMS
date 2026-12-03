namespace Mdms.Web.Infrastructure.Auth;

/// <summary>Authorization policy names, one per role area.</summary>
public static class Policies
{
    public const string Customer = "CustomerArea";
    public const string ZoneAdmin = "ZoneArea";
    public const string Enterprise = "EnterpriseArea";
}
