using System.Globalization;
using eWatson.Primitives.Results;
using Shouldly;

namespace eWatson.Passkeys.Tests;

public sealed class PasskeyErrorsTests
{
    private static readonly Func<ResultError>[] All =
    [
        () => PasskeyErrors.RegistrationExpired,
        () => PasskeyErrors.RegistrationInvalid,
        () => PasskeyErrors.SignInExpired,
        () => PasskeyErrors.SignInInvalid,
    ];

    [Theory]
    [InlineData("uk")]
    [InlineData("uk-UA")]
    public void Message_UkrainianCulture_IsUkrainian(string culture)
    {
        var error = InCulture(culture, () => PasskeyErrors.SignInInvalid);

        error.Message.ShouldBe("Ключ доступу не розпізнано. Спробуйте ще раз або зверніться до адміністратора");
        error.Code.ShouldBe("passkeys.signin.invalid");
    }

    [Theory]
    [InlineData("")]
    [InlineData("en")]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    public void Message_OtherCulture_IsEnglish(string culture)
    {
        var error = InCulture(culture, () => PasskeyErrors.SignInInvalid);

        error.Message.ShouldBe("Could not sign in with the passkey.");
        error.Code.ShouldBe("passkeys.signin.invalid");
    }

    [Fact]
    public void EveryError_HasBothTexts_AndTheSameCode()
    {
        foreach (var read in All)
        {
            var english = InCulture("en", read);
            var ukrainian = InCulture("uk", read);

            english.Message.ShouldNotBeNullOrWhiteSpace();
            ukrainian.Message.ShouldNotBeNullOrWhiteSpace();
            ukrainian.Message.ShouldNotBe(english.Message);
            ukrainian.Code.ShouldBe(english.Code);
            ukrainian.Kind.ShouldBe(ErrorKind.Validation);
        }
    }

    // Each read makes a new error; callers compare errors, so two reads must be equal.
    [Fact]
    public void Error_ReadTwiceInOneCulture_IsEqual()
        => InCulture("uk", () => PasskeyErrors.RegistrationExpired)
            .ShouldBe(InCulture("uk", () => PasskeyErrors.RegistrationExpired));

    // The culture of this test only: CurrentUICulture flows with the test, as with a request.
    private static T InCulture<T>(string name, Func<T> read)
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name);
        try
        {
            return read();
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }
}
