namespace Mdms.Contracts.Users;

public sealed record UserDto
{
    //Id, Name, Email, Phone, Role, ZoneId, ZoneName, Status, CreatedAt;
    public int Id {get;init;}
    public string Name {get;init;} = string.Empty;
    public string Email {get;init;} = string.Empty;
    public string? Phone {get;init;}
    public string Role {get;init;} = string.Empty;
    public int? ZoneId {get;init;}
    public string? ZoneName {get;init;}
    public string Status {get;init;} = string.Empty;
    public DateTimeOffset CreatedAt {get;init;}
    public int MeterCount {get;init;}
}