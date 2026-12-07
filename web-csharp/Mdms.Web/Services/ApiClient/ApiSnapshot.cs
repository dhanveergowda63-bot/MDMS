namespace Mdms.Web.Services.ApiClient;

internal static class ApiSnapshot
{
    // A failed data source leaves the other dashboard sections usable. Authentication still uses the MVC filter.
    public static async Task<(T? Data, string? Error)> ReadAsync<T>(Func<Task<T>> read)
    {
        try { return (await read(), null); }
        catch (ApiException ex) when (ex is not ApiUnauthorizedException and not ApiForbiddenException)
        {
            return (default, ex.Message);
        }
    }
}
