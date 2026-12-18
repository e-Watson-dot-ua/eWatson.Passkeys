namespace eWatson.Passkeys.Sample;

/// <summary>A one-time registration code, without the code itself: it is stored by its hash.</summary>
public sealed record SampleCode(Guid Id, Guid UserId, DateTimeOffset ExpiresAt, bool IsUsed = false);
