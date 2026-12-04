using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using ShiftOps.Api.Auth;
using ShiftOps.Api.Common;
using ShiftOps.Api.Domain;
using ShiftOps.Api.DTOs;
using ShiftOps.Api.Services;
using ShiftOps.UnitTests.Helpers;

namespace ShiftOps.UnitTests.Services;

public class AuthServiceTests : IDisposable
{
    private readonly TestDb _t = new();
    private readonly PasswordHasher<User> _hasher = new();
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        var jwt = Options.Create(new JwtOptions { Key = new string('k', 48), ExpiryMinutes = 60 });
        _sut = new AuthService(_t.Db, _hasher, new TokenService(jwt, _t.Clock));

        var crew = new User { Username = "crew1", DisplayName = "Crew One", Role = UserRole.Crew };
        crew.PasswordHash = _hasher.HashPassword(crew, "Secret123!");
        var disabled = new User { Username = "gone", DisplayName = "Former", Role = UserRole.Crew, IsActive = false };
        disabled.PasswordHash = _hasher.HashPassword(disabled, "Secret123!");
        _t.Db.Users.AddRange(crew, disabled);
        _t.Db.SaveChanges();
    }

    public void Dispose() => _t.Dispose();

    [Fact]
    public async Task Valid_login_returns_a_jwt_carrying_the_users_role()
    {
        var result = await _sut.LoginAsync(new LoginRequest("  CREW1 ", "Secret123!"));

        result.User.Role.Should().Be("Crew");
        var token = new JwtSecurityTokenHandler().ReadJwtToken(result.Token);
        token.Claims.Should().Contain(c => c.Type == "role" && c.Value == "Crew");
        token.Claims.Should().Contain(c => c.Type == "sub" && c.Value == result.User.Id.ToString());
        result.ExpiresAtUtc.Should().Be(TestDb.FixedNow.UtcDateTime.AddMinutes(60));
    }

    [Theory]
    [InlineData("crew1", "wrong-password")]
    [InlineData("nobody", "Secret123!")]
    [InlineData("gone", "Secret123!")] // deactivated staff can't log in
    public async Task Invalid_credentials_fail_with_the_same_generic_message(string user, string pass)
    {
        var act = () => _sut.LoginAsync(new LoginRequest(user, pass));
        await act.Should().ThrowAsync<AuthenticationFailedException>().WithMessage("Invalid username or password.");
    }
}
