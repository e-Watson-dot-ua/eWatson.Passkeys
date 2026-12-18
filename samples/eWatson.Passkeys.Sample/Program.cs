using System.Security.Claims;
using System.Security.Cryptography;
using eWatson.Passkeys;
using eWatson.Passkeys.AspNetCore;
using eWatson.Passkeys.AspNetCore.Extensions;
using eWatson.Passkeys.Extensions;
using eWatson.Passkeys.RegistrationCodes;
using eWatson.Passkeys.Sample;

var builder = WebApplication.CreateBuilder(args);

// The ceremonies. The origins are those of Properties/launchSettings.json.
builder.Services.AddPasskeys(o =>
{
    o.ServerDomain = "localhost";
    o.ServerName = "eWatson.Passkeys sample";
    o.Origins.Add("http://localhost:5265");
    o.Origins.Add("https://localhost:7223");
});

// The token. A new key at every start: the sessions are in memory and gone after a restart anyway.
// An application keeps its key secret and the same across restarts.
builder.Services.AddPasskeyToken(o =>
{
    o.SigningKey = RandomNumberGenerator.GetBytes(PasskeyTokenOptions.MinimumKeyBytes);
    o.Issuer = "passkeys-sample";
    o.Audience = "passkeys-sample";
    o.CookieName = "__Host-passkeys-sample";
});
builder.Services.AddPasskeyAuthentication();
builder.Services.AddAuthorization();
builder.Services.AddPasskeyRateLimit();

// The storage: one instance in memory, as the library's store and sessions too.
builder.Services.AddSingleton<InMemoryStorage>();
builder.Services.AddSingleton<IPasskeyStore>(sp => sp.GetRequiredService<InMemoryStorage>());
builder.Services.AddSingleton<IPasskeySessions>(sp => sp.GetRequiredService<InMemoryStorage>());
builder.Services.AddScoped<IPasskeyAccounts, SampleAccounts>();

var app = builder.Build();

// The page: wwwroot/index.html at "/".
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapPasskeyEndpoints("/auth/passkeys");
app.MapPasskeyScript("/passkeys.js");

// Who is signed in: the name comes from InMemoryStorage, on every request.
app.MapGet("/me", (ClaimsPrincipal user) => new { name = user.FindFirstValue(ClaimTypes.Name) })
    .RequireAuthorization();

// The first user, and a code to register the first passkey. Shown on the console only: an
// application gives it to the user another way, once, and never writes it to a log.
var storage = app.Services.GetRequiredService<InMemoryStorage>();
var firstUser = storage.AddUser("First user");
var code = RegistrationCode.Generate();
storage.AddCode(firstUser.Id, code.Hash, DateTimeOffset.UtcNow.AddHours(1));
Console.WriteLine($"Registration code for \"{firstUser.Name}\", valid for one hour: {code.Display}");

await app.RunAsync();
