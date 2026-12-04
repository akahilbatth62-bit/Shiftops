namespace ShiftOps.Api.Auth;

public class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "ShiftOps";
    public string Audience { get; set; } = "ShiftOps.Client";

    /// <summary>
    /// HMAC signing key (at least 32 characters). NEVER commit it: supply it via
    /// user-secrets, the Jwt__Key environment variable, or let Development generate a temporary one.
    /// </summary>
    public string Key { get; set; } = string.Empty;

    public int ExpiryMinutes { get; set; } = 480; // one long shift
}
