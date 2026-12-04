using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ShiftOps.Api.Auth;
using ShiftOps.Api.Common;
using ShiftOps.Api.Data;
using ShiftOps.Api.Domain;
using ShiftOps.Api.DTOs;

namespace ShiftOps.Api.Services;

public interface IAuthService
{
    Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<UserDto> GetUserAsync(int userId, CancellationToken ct = default);
    Task<List<UserDto>> ListUsersAsync(CancellationToken ct = default);
}

public class AuthService(ShiftOpsDbContext db, IPasswordHasher<User> hasher, ITokenService tokens) : IAuthService
{
    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var username = request.Username.Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(u => u.Username == username, ct);

        // Same message for "no such user" and "wrong password" so attackers can't
        // discover which usernames exist.
        if (user is null || !user.IsActive ||
            hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
        {
            throw new AuthenticationFailedException("Invalid username or password.");
        }

        var (token, expires) = tokens.CreateToken(user);
        return new LoginResponse(token, expires, user.ToDto());
    }

    public async Task<UserDto> GetUserAsync(int userId, CancellationToken ct = default)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw NotFoundException.For<User>(userId);
        return user.ToDto();
    }

    public async Task<List<UserDto>> ListUsersAsync(CancellationToken ct = default) =>
        (await db.Users.AsNoTracking().OrderBy(u => u.Role).ThenBy(u => u.DisplayName).ToListAsync(ct))
        .Select(u => u.ToDto()).ToList();
}
