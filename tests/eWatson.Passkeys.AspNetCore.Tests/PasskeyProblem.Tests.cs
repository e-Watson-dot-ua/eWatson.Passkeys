using eWatson.Primitives.Results;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace eWatson.Passkeys.AspNetCore.Tests;

public sealed class PasskeyProblemTests
{
    // A ceremony error as the endpoints return it: 400, its text, its code.
    [Fact]
    public void From_CeremonyError_400WithTitleAndCode()
    {
        var problem = PasskeyProblem.From(PasskeyErrors.SignInInvalid);

        problem.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        problem.ProblemDetails.Status.ShouldBe(StatusCodes.Status400BadRequest);
        problem.ProblemDetails.Title.ShouldBe(PasskeyErrors.SignInInvalid.Message);
        problem.ProblemDetails.Extensions[PasskeyProblem.CodeKey].ShouldBe("passkeys.signin.invalid");
    }

    // Errors of the application (from IPasskeyAccounts) keep their own kind.
    [Theory]
    [InlineData(ErrorKind.General, StatusCodes.Status400BadRequest)]
    [InlineData(ErrorKind.Validation, StatusCodes.Status400BadRequest)]
    [InlineData(ErrorKind.Unauthorized, StatusCodes.Status401Unauthorized)]
    [InlineData(ErrorKind.Forbidden, StatusCodes.Status403Forbidden)]
    [InlineData(ErrorKind.NotFound, StatusCodes.Status404NotFound)]
    [InlineData(ErrorKind.Conflict, StatusCodes.Status409Conflict)]
    [InlineData(ErrorKind.Internal, StatusCodes.Status500InternalServerError)]
    public void From_Kind_StatusOfTheKind(ErrorKind kind, int status)
    {
        var problem = PasskeyProblem.From(new ResultError(kind, "app.thing.reason", "Text"));

        problem.StatusCode.ShouldBe(status);
        problem.ProblemDetails.Extensions[PasskeyProblem.CodeKey].ShouldBe("app.thing.reason");
    }

    [Fact]
    public void StatusOf_UnknownKind_400()
    {
        PasskeyProblem.StatusOf((ErrorKind)999).ShouldBe(StatusCodes.Status400BadRequest);
    }

    [Fact]
    public void From_Null_Throws()
    {
        Should.Throw<ArgumentNullException>(() => PasskeyProblem.From(null!));
    }
}
