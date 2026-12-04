using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace ShiftOps.Api.Auth;

public interface ICurrentUser
{
    int UserId { get; }
    string Role { get; }
    bool IsInRole(string role);
}

/// <summary>
/// Reads the logged-in user from the validated JWT on the current HTTP request.
/// Services depend on this interface (not HttpContext) so they can be unit tested with a fake.
/// </summary>
public class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal Principal =>
        accessor.HttpContext?.User ?? throw new InvalidOperationException("No HTTP context.");

    public int UserId
    {
        get
        {
            var sub = Principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
            return int.TryParse(sub, out var id) ? id : throw new UnauthorizedAccessException("Missing user id claim.");
        }
    }

    public string Role => Principal.FindFirstValue("role") ?? string.Empty;

    public bool IsInRole(string role) => Principal.IsInRole(role);
}
