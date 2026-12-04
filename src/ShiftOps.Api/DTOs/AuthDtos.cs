namespace ShiftOps.Api.DTOs;

// DTOs ("data transfer objects") are the shapes the API sends and receives.
// We never return EF entities directly: that would leak PasswordHash and couple
// the public API to the database schema.

public record LoginRequest(string Username, string Password);

public record UserDto(int Id, string Username, string DisplayName, string Role);

public record LoginResponse(string Token, DateTime ExpiresAtUtc, UserDto User);
