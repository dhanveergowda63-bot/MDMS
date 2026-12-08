using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Common;

public enum Outcome { Ok, NotFound, Invalid, Conflict, Unauthorized, Forbidden }

/// <summary>
/// What a write use case (a *Commands class) did. Commands know nothing about HTTP;
/// the controller turns the outcome into a response with <see cref="CommandResultExtensions"/>.
/// </summary>
public sealed record CommandResult<T>
{
    public Outcome Outcome { get; private init; }
    public T? Value { get; private init; }

    // Conflict / Unauthorized / Forbidden: the ProblemDetails title.
    public string? Title { get; private init; }

    // Invalid: the request field and its messages (become ValidationProblemDetails errors).
    public string? Field { get; private init; }
    public IReadOnlyList<string> Errors { get; private init; } = [];

    public static CommandResult<T> Ok(T value) => new() { Outcome = Outcome.Ok, Value = value };
    public static CommandResult<T> NotFound() => new() { Outcome = Outcome.NotFound };
    public static CommandResult<T> Conflict(string title) => new() { Outcome = Outcome.Conflict, Title = title };
    public static CommandResult<T> Unauthorized(string title) => new() { Outcome = Outcome.Unauthorized, Title = title };
    public static CommandResult<T> Forbidden(string title) => new() { Outcome = Outcome.Forbidden, Title = title };

    public static CommandResult<T> Invalid(string field, params IReadOnlyList<string> errors) =>
        new() { Outcome = Outcome.Invalid, Field = field, Errors = errors };

    /// <summary>Same outcome with the value changed, e.g. a count wrapped as { updated }.</summary>
    public CommandResult<TOut> Map<TOut>(Func<T, TOut> map) => new()
    {
        Outcome = Outcome,
        Value = Outcome == Outcome.Ok ? map(Value!) : default,
        Title = Title,
        Field = Field,
        Errors = Errors,
    };
}

public static class CommandResultExtensions
{
    /// <summary>200 with the value, or the matching error response.</summary>
    public static ActionResult<T> ToActionResult<T>(this ControllerBase controller, CommandResult<T> result)
    {
        if (result.Outcome == Outcome.Ok) return result.Value!;
        return controller.ToErrorResult(result);
    }

    /// <summary>204 on success, otherwise the matching error response.</summary>
    public static IActionResult ToNoContentResult<T>(this ControllerBase controller, CommandResult<T> result) =>
        result.Outcome == Outcome.Ok ? controller.NoContent() : controller.ToErrorResult(result);

    public static ActionResult ToErrorResult<T>(this ControllerBase controller, CommandResult<T> result)
    {
        switch (result.Outcome)
        {
            case Outcome.NotFound:
                return controller.NotFound();
            case Outcome.Conflict:
                return controller.Problem(statusCode: StatusCodes.Status409Conflict, title: result.Title);
            case Outcome.Unauthorized:
                return controller.Problem(statusCode: StatusCodes.Status401Unauthorized, title: result.Title);
            case Outcome.Forbidden:
                return controller.Problem(statusCode: StatusCodes.Status403Forbidden, title: result.Title);
            case Outcome.Invalid:
                foreach (string error in result.Errors)
                {
                    controller.ModelState.AddModelError(result.Field ?? string.Empty, error);
                }
                return controller.ValidationProblem(controller.ModelState);
            default:
                throw new InvalidOperationException($"{result.Outcome} is not an error outcome.");
        }
    }
}
