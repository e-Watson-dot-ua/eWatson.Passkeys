using eWatson.Primitives.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// An expected failure of a passkey endpoint as ProblemDetails: the status by its kind, its text as the
/// title and its stable code.
/// </summary>
internal static class PasskeyProblem
{
    // Code: an extension member, stable; the application chooses its own text by it.
    // Status by kind: Validation and General 400, Unauthorized 401, Forbidden 403, NotFound 404,
    // Conflict 409, Internal 500. An unknown kind: 400, never a success.

    public const string CodeKey = "code";

    public static ProblemHttpResult From(ResultError error)
    {
        ArgumentNullException.ThrowIfNull(error);

        return TypedResults.Problem(
            statusCode: StatusOf(error.Kind),
            title: error.Message,
            extensions: new Dictionary<string, object?> { [CodeKey] = error.Code });
    }

    // A failed Result always carries its error; one without would be a bug of the application.
    public static ResultError ErrorOf(ResultError? error) => error ?? ResultError.Internal();

    internal static int StatusOf(ErrorKind kind) => kind switch
    {
        ErrorKind.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
        ErrorKind.NotFound => StatusCodes.Status404NotFound,
        ErrorKind.Conflict => StatusCodes.Status409Conflict,
        ErrorKind.Internal => StatusCodes.Status500InternalServerError,
        _ => StatusCodes.Status400BadRequest,
    };
}
