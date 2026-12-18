using System.Security.Claims;
using System.Text.Json;
using Shouldly;

namespace eWatson.Passkeys.AspNetCore.Tests;

public sealed class PasskeyRegistrantTests
{
    // A registrant that reaches a log must not show the one-time code in its body.
    [Fact]
    public void ToString_BodyWithCode_CodeHidden()
    {
        using var body = JsonDocument.Parse("""{ "code": "K7MX-Q2PD-4RHW" }""");
        var registrant = new PasskeyRegistrant(new ClaimsPrincipal(), body.RootElement.Clone());

        var text = registrant.ToString();

        text.ShouldNotContain("K7MX");
        text.ShouldContain("hidden");
    }
}
