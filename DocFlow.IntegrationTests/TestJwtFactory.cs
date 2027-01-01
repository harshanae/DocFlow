using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;

namespace DocFlow.IntegrationTests;

/// <summary>
/// Generates real RS256-signed JWTs using an ephemeral test RSA keypair so
/// integration tests exercise the real JwtBearer, TenantResolutionMiddleware,
/// KeycloakClaimsTransformation, and authorization policy pipeline without
/// booting Keycloak for every test.
/// </summary>
public sealed class TestJwtFactory : IDisposable
{
    public const string Issuer = "https://test-keycloak.local/realms/docflow";
    public const string DefaultAudience = "docflow-api";

    private readonly RSA _rsa = RSA.Create(2048);

    public RsaSecurityKey SigningKey { get; }

    public TestJwtFactory()
    {
        SigningKey = new RsaSecurityKey(_rsa) { KeyId = "test-key-1" };
    }

    public string CreateToken(
        string? tenantId = "tenant-a",
        string scopes = "documents:read documents:write",
        string[]? roles = null,
        string audience = DefaultAudience,
        bool expired = false)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString()),
            new("scope", scopes)
        };

        if (tenantId is not null)
            claims.Add(new Claim("tenant_id", tenantId));

        if (roles is { Length: > 0 })
        {
            var realmAccess = JsonSerializer.Serialize(new { roles });
            claims.Add(new Claim("realm_access", realmAccess));
        }

        var now = DateTime.UtcNow;
        var notBefore = expired ? now.AddMinutes(-10) : now.AddMinutes(-1);
        var expires = expired ? now.AddMinutes(-5) : now.AddMinutes(5);

        var credentials = new SigningCredentials(SigningKey, SecurityAlgorithms.RsaSha256);

        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: audience,
            claims: claims,
            notBefore: notBefore,
            expires: expires,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public void Dispose() => _rsa.Dispose();
}
