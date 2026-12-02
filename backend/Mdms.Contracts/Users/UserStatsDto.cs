namespace Mdms.Contracts.Users;

public sealed record UserStatsDto
{
    public int Active {get;init;}
    public int Deactivated {get;init;}

}