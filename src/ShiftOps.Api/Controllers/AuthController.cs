using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShiftOps.Api.Auth;
using ShiftOps.Api.DTOs;
using ShiftOps.Api.Services;

namespace ShiftOps.Api.Controllers;

// Controllers are deliberately thin: read HTTP input, call a service, return a status code.
// All business rules live in Services so they can be unit tested without HTTP.

[ApiController]
[Route("api/auth")]
public class AuthController(IAuthService auth, ICurrentUser currentUser) : ControllerBase
{
    /// <summary>Exchange a username and password for a JWT bearer token.</summary>
    [HttpPost("login")]
    [AllowAnonymous] // the one endpoint you can call without a token
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken ct) =>
        Ok(await auth.LoginAsync(request, ct));

    /// <summary>The currently logged-in user (decoded from the token).</summary>
    [HttpGet("me")]
    public async Task<ActionResult<UserDto>> Me(CancellationToken ct) =>
        Ok(await auth.GetUserAsync(currentUser.UserId, ct));
}

[ApiController]
[Route("api/users")]
[Authorize(Roles = Roles.Manager)]
public class UsersController(IAuthService auth) : ControllerBase
{
    /// <summary>All staff accounts (Manager only).</summary>
    [HttpGet]
    public async Task<ActionResult<List<UserDto>>> List(CancellationToken ct) => Ok(await auth.ListUsersAsync(ct));
}
