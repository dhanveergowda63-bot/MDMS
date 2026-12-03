namespace Mdms.Web.Services.ApiClient;

/// <summary>The API answered with an error status.</summary>
public class ApiException(int statusCode, string? message = null, Exception? inner = null)
    : Exception(message ?? $"The MDMS API returned status {statusCode}.", inner)
{
    public int StatusCode { get; } = statusCode;
}

/// <summary>404 from the API: the record does not exist.</summary>
public sealed class ApiNotFoundException(string path)
    : ApiException(404, $"The MDMS API has no record at {path}.");

/// <summary>The API could not be reached (not running, wrong URL or timeout).</summary>
public sealed class ApiUnavailableException(Exception inner)
    : ApiException(503, "The MDMS API could not be reached.", inner);
