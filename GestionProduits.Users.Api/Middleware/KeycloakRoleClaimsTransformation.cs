using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;

namespace GestionProduits.Users.Api.Middleware;

// Keycloak stocke les rôles dans realm_access.roles (JSON imbriqué).
// ASP.NET Core [Authorize(Roles = "Admin")] lit ClaimTypes.Role.
// Cette transformation mappe les deux à chaque requête authentifiée.
public class KeycloakRoleClaimsTransformation : IClaimsTransformation
{
    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not ClaimsIdentity { IsAuthenticated: true } identity)
            return Task.FromResult(principal);

        var realmAccess = identity.FindFirst("realm_access")?.Value;
        if (realmAccess is null)
            return Task.FromResult(principal);

        try
        {
            using var doc = JsonDocument.Parse(realmAccess);
            if (doc.RootElement.TryGetProperty("roles", out var roles))
            {
                foreach (var r in roles.EnumerateArray())
                {
                    var name = r.GetString();
                    if (!string.IsNullOrEmpty(name) && !identity.HasClaim(ClaimTypes.Role, name))
                        identity.AddClaim(new Claim(ClaimTypes.Role, name));
                }
            }
        }
        catch { /* claim malformé — ignorer silencieusement */ }

        return Task.FromResult(principal);
    }
}
