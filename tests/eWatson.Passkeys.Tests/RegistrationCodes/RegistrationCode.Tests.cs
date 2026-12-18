using eWatson.Passkeys.RegistrationCodes;
using Shouldly;

namespace eWatson.Passkeys.Tests.RegistrationCodes;

public sealed class RegistrationCodeTests
{
    [Fact]
    public void Generate_ShowsThreeGroupsWithoutLookAlikes()
        => RegistrationCode.Generate().Display
            .ShouldMatch("^[2-9A-HJKMNP-TV-Z]{4}-[2-9A-HJKMNP-TV-Z]{4}-[2-9A-HJKMNP-TV-Z]{4}$");

    [Fact]
    public void Generate_Twice_GivesDifferentCodes()
        => RegistrationCode.Generate().Display.ShouldNotBe(RegistrationCode.Generate().Display);

    [Fact]
    public void Hash_Is32BytesAndMatchesTheShownCode()
    {
        var code = RegistrationCode.Generate();

        code.Hash.Length.ShouldBe(32);
        RegistrationCode.HashOf(code.Display).ShouldBe(code.Hash);
    }

    // Codes already issued by applications (Tertia) keep working only while this hash never changes.
    [Fact]
    public void HashOf_KnownCode_GivesTheSameHashAsBefore()
        => Convert.ToHexString(RegistrationCode.HashOf("K7MX-Q2PD-4RHW"))
            .ShouldBe("F2F6BF1C50A54E6A8B49DFDA5EC6B4C492A285A2DDEA9F5737B9A11F0825D688");

    // Lower case, spaces, no dashes, Cyrillic К М Х Р Н from a Ukrainian layout.
    [Theory]
    [InlineData("k7mx-q2pd-4rhw")]
    [InlineData(" K7MX Q2PD 4RHW ")]
    [InlineData("K7MXQ2PD4RHW")]
    [InlineData("к7мх-q2рd-4rнw")]
    public void HashOf_TypedVariants_GiveTheSameHash(string typed)
        => RegistrationCode.HashOf(typed).ShouldBe(RegistrationCode.HashOf("K7MX-Q2PD-4RHW"));

    [Fact]
    public void HashOf_DifferentCodes_GiveDifferentHashes()
        => RegistrationCode.HashOf("K7MX-Q2PD-4RHW").ShouldNotBe(RegistrationCode.HashOf("K7MX-Q2PD-4RHX"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" - ")]
    public void HashOf_Nothing_GivesTheHashOfEmpty(string? typed)
        => RegistrationCode.HashOf(typed).ShouldBe(RegistrationCode.HashOf(string.Empty));

    [Fact]
    public void ToString_NeverShowsTheCode()
    {
        var code = RegistrationCode.Generate();

        code.ToString().ShouldNotContain(code.Display[..4]);
    }
}
