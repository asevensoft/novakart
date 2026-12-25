namespace NovaKart.WebApi.Authentication;

public sealed class JwtSettings
{
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public string PrivateKeyPem { get; set; } = string.Empty;
    public int LifetimeMinutes { get; set; } = 15;
}
