using Microsoft.AspNetCore.Authentication;
using System.Security.Claims;
using System.Text.Json;

namespace DocFlow.API.Auth.Models
{
    // keycloak puts roles nested inside realm_access
    public sealed class KeycloakClaimsTransformation: IClaimsTransformation
    {
        public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
        {
            if (principal.Identity is not ClaimsIdentity identity || !identity.IsAuthenticated) return Task.FromResult(principal);

            var realmAccess = identity.FindFirst("realm_access")?.Value;

            if (string.IsNullOrWhiteSpace(realmAccess)) return Task.FromResult(principal);

            using var doc = JsonDocument.Parse(realmAccess);

            if (doc.RootElement.TryGetProperty("roles", out var roles))
            {
                foreach (var role in roles.EnumerateArray())
                {
                    var value = role.GetString();

                    if (!string.IsNullOrEmpty(value) && !identity.HasClaim(ClaimTypes.Role, value))
                    {
                        identity.AddClaim(new Claim(ClaimTypes.Role, value));
                    }
                }
            }

            return Task.FromResult(principal);
        }
    }
}
