using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GestionProduits.Auth.Api.Services.Interfaces;

namespace GestionProduits.Auth.Api.Services.Implementations;

public class KeycloakService : IKeycloakService
{
    private readonly IHttpClientFactory _factory;
    private readonly string _baseUrl;
    private readonly string _realm;
    private readonly string _clientId;
    private readonly string _adminUser;
    private readonly string _adminPass;
    private readonly ILogger<KeycloakService> _logger;

    private static readonly HashSet<string> SystemRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "offline_access", "uma_authorization"
    };

    public KeycloakService(IHttpClientFactory factory, IConfiguration config, ILogger<KeycloakService> logger)
    {
        _factory   = factory;
        _baseUrl   = (config["Keycloak:BaseUrl"]       ?? "http://localhost:8090").TrimEnd('/');
        _realm     = config["Keycloak:Realm"]          ?? "gestionproduits";
        _clientId  = config["Keycloak:ClientId"]       ?? "gestionproduits-app";
        _adminUser = config["Keycloak:AdminUser"]      ?? "admin";
        _adminPass = config["Keycloak:AdminPassword"]  ?? "admin";
        _logger    = logger;
    }

    public async Task<KeycloakTokenResult?> LoginAsync(string email, string password)
    {
        using var client = _factory.CreateClient("keycloak");
        var res = await client.PostAsync(
            $"{_baseUrl}/realms/{_realm}/protocol/openid-connect/token",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "password",
                ["client_id"]  = _clientId,
                ["username"]   = email,
                ["password"]   = password,
                ["scope"]      = "openid profile email"
            }));

        if (!res.IsSuccessStatusCode)
        {
            _logger.LogWarning("Keycloak login échoué : {Status}", res.StatusCode);
            return null;
        }

        var raw = await res.Content.ReadFromJsonAsync<KeycloakRawToken>();
        return raw is null ? null : new KeycloakTokenResult(raw.AccessToken, raw.RefreshToken, raw.ExpiresIn);
    }

    public async Task<(bool Success, string? Error)> RegisterAsync(
        Guid id, string firstName, string lastName, string email, string password)
    {
        var adminToken = await GetAdminTokenAsync();
        if (adminToken is null)
            return (false, "Impossible d'obtenir le token admin Keycloak");

        using var client = _factory.CreateClient("keycloak");

        // 1. Créer l'utilisateur avec l'UUID choisi
        var userPayload = new
        {
            id           = id.ToString(),
            username     = email,
            email,
            firstName,
            lastName,
            enabled      = true,
            emailVerified = true,
            credentials  = new[] { new { type = "password", value = password, temporary = false } }
        };

        using var createReq = new HttpRequestMessage(HttpMethod.Post,
            $"{_baseUrl}/admin/realms/{_realm}/users");
        createReq.Headers.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", adminToken);
        createReq.Content = JsonContent.Create(userPayload);

        var createRes = await client.SendAsync(createReq);

        if (createRes.StatusCode == System.Net.HttpStatusCode.Conflict)
            return (false, "Email déjà utilisé");

        if (!createRes.IsSuccessStatusCode)
        {
            var err = await createRes.Content.ReadAsStringAsync();
            _logger.LogError("Keycloak register échoué : {Status} {Body}", createRes.StatusCode, err);
            return (false, "Erreur lors de la création dans Keycloak");
        }

        // 2. Assigner le rôle "User" au nouvel utilisateur
        await AssignRealmRoleAsync(client, adminToken, id.ToString(), "User");

        return (true, null);
    }

    public async Task<KeycloakTokenResult?> RefreshAsync(string refreshToken)
    {
        using var client = _factory.CreateClient("keycloak");
        var res = await client.PostAsync(
            $"{_baseUrl}/realms/{_realm}/protocol/openid-connect/token",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"]    = "refresh_token",
                ["client_id"]     = _clientId,
                ["refresh_token"] = refreshToken
            }));

        if (!res.IsSuccessStatusCode)
        {
            _logger.LogWarning("Keycloak refresh échoué : {Status}", res.StatusCode);
            return null;
        }

        var raw = await res.Content.ReadFromJsonAsync<KeycloakRawToken>();
        return raw is null ? null : new KeycloakTokenResult(raw.AccessToken, raw.RefreshToken, raw.ExpiresIn);
    }

    public async Task LogoutAsync(string refreshToken)
    {
        try
        {
            using var client = _factory.CreateClient("keycloak");
            await client.PostAsync(
                $"{_baseUrl}/realms/{_realm}/protocol/openid-connect/logout",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["client_id"]     = _clientId,
                    ["refresh_token"] = refreshToken
                }));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Keycloak logout non critique échoué");
        }
    }

    // ── Helpers privés ────────────────────────────────────────────────────

    private async Task<string?> GetAdminTokenAsync()
    {
        using var client = _factory.CreateClient("keycloak");
        var res = await client.PostAsync(
            $"{_baseUrl}/realms/master/protocol/openid-connect/token",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "password",
                ["client_id"]  = "admin-cli",
                ["username"]   = _adminUser,
                ["password"]   = _adminPass
            }));

        if (!res.IsSuccessStatusCode) return null;
        var raw = await res.Content.ReadFromJsonAsync<KeycloakRawToken>();
        return raw?.AccessToken;
    }

    private async Task AssignRealmRoleAsync(HttpClient client, string adminToken, string userId, string roleName)
    {
        try
        {
            // Récupérer la représentation du rôle (id + name)
            using var roleReq = new HttpRequestMessage(HttpMethod.Get,
                $"{_baseUrl}/admin/realms/{_realm}/roles/{roleName}");
            roleReq.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", adminToken);

            var roleRes = await client.SendAsync(roleReq);
            if (!roleRes.IsSuccessStatusCode)
            {
                _logger.LogWarning("Rôle {Role} introuvable dans le realm {Realm}", roleName, _realm);
                return;
            }

            var role = await roleRes.Content.ReadFromJsonAsync<KeycloakRole>();
            if (role is null) return;

            // Assigner le rôle à l'utilisateur
            using var assignReq = new HttpRequestMessage(HttpMethod.Post,
                $"{_baseUrl}/admin/realms/{_realm}/users/{userId}/role-mappings/realm");
            assignReq.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", adminToken);
            assignReq.Content = JsonContent.Create(new[] { role });

            await client.SendAsync(assignReq);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Impossible d'assigner le rôle {Role} à {UserId}", roleName, userId);
        }
    }

    // ── Décodage JWT (sans re-validation de signature) ───────────────────

    public static ClaimsPayload DecodePayload(string jwt)
    {
        var parts = jwt.Split('.');
        if (parts.Length < 2)
            throw new InvalidOperationException("JWT malformé");

        var segment = parts[1];
        // Compléter le padding base64
        segment = (segment.Length % 4) switch
        {
            2 => segment + "==",
            3 => segment + "=",
            _ => segment
        };
        segment = segment.Replace('-', '+').Replace('_', '/');

        var json = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(segment));
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var sub       = root.TryGetProperty("sub",         out var s)  ? s.GetString()  ?? "" : "";
        var email     = root.TryGetProperty("email",       out var em) ? em.GetString() ?? "" : "";
        var firstName = root.TryGetProperty("given_name",  out var fn) ? fn.GetString() ?? "" : "";
        var lastName  = root.TryGetProperty("family_name", out var ln) ? ln.GetString() ?? "" : "";

        // Extraire le premier rôle applicatif (hors rôles système Keycloak)
        var role = "User";
        if (root.TryGetProperty("realm_access", out var ra) &&
            ra.TryGetProperty("roles", out var roles))
        {
            foreach (var r in roles.EnumerateArray())
            {
                var name = r.GetString() ?? "";
                if (!SystemRoles.Contains(name) && !name.StartsWith("default-roles-", StringComparison.OrdinalIgnoreCase))
                {
                    role = name;
                    break;
                }
            }
        }

        Guid id = Guid.TryParse(sub, out var g) ? g : Guid.NewGuid();
        return new ClaimsPayload(id, email, firstName, lastName, role);
    }
}

// ── Modèles internes ──────────────────────────────────────────────────────

file class KeycloakRawToken
{
    [JsonPropertyName("access_token")]  public string AccessToken  { get; set; } = "";
    [JsonPropertyName("refresh_token")] public string RefreshToken { get; set; } = "";
    [JsonPropertyName("expires_in")]    public int    ExpiresIn    { get; set; }
}

file class KeycloakRole
{
    [JsonPropertyName("id")]            public string Id            { get; set; } = "";
    [JsonPropertyName("name")]          public string Name          { get; set; } = "";
    [JsonPropertyName("composite")]     public bool   Composite     { get; set; }
    [JsonPropertyName("clientRole")]    public bool   ClientRole    { get; set; }
    [JsonPropertyName("containerId")]   public string ContainerId   { get; set; } = "";
}

public record ClaimsPayload(Guid Id, string Email, string FirstName, string LastName, string Role);
