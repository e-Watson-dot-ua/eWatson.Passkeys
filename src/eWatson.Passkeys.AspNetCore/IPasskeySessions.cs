using System.Security.Claims;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// The application's sessions, asked on every request whether the token's session is still open.
/// Implemented by the application; register it scoped.
/// </summary>
/// <remarks>
/// Each check gets a scope of its own, so a database connection goes back to the pool at once,
/// even while a long request (an event stream) stays open.
/// </remarks>
public interface IPasskeySessions
{
    /// <summary>
    /// Finds the session if it is still open and gives the claims the application adds to the user.
    /// </summary>
    /// <param name="session">The session, user and passkey the token names.</param>
    /// <param name="cancellationToken">The request's cancellation token.</param>
    /// <returns>
    /// <see langword="null"/> when the session is not open (signed out, passkey revoked, unknown):
    /// the request is not authenticated. Otherwise the claims to add, such as the role
    /// (<see cref="ClaimTypes.Role"/>); may be empty.
    /// </returns>
    Task<IReadOnlyList<Claim>?> FindActiveAsync(PasskeySession session, CancellationToken cancellationToken);
}
