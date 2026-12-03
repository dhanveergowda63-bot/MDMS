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

/// <summary>400 on a save: the API rejected some fields. Errors are keyed by field name.</summary>
public sealed class ApiValidationException(IReadOnlyDictionary<string, string[]> errors)
    : ApiException(400, "The MDMS API rejected some values.")
{
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}

/// <summary>409 on a save, e.g. the email is already used by another account.</summary>
public sealed class ApiConflictException(string detail) : ApiException(409, detail);

/// <summary>The API could not be reached (not running, wrong URL or timeout).</summary>
public sealed class ApiUnavailableException(Exception inner)
    : ApiException(503, "The MDMS API could not be reached.", inner);
