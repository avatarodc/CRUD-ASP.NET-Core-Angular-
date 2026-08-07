using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json.Serialization;
using GestionProduits.Users.Api.Data;
using GestionProduits.Users.Api.Models.DTOs;
using GestionProduits.Users.Api.Models.Entities;
using GestionProduits.Users.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionProduits.Users.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/users")]
public class UsersController : ControllerBase
{
    private readonly UsersDbContext           _db;
    private readonly ICacheService            _cache;
    private readonly IHttpClientFactory       _http;
    private readonly ILogger<UsersController> _logger;
    private readonly string _keycloakBaseUrl;
    private readonly string _keycloakRealm;
    private readonly string _keycloakAdminUser;
    private readonly string _keycloakAdminPass;

    private const string StatsCacheKey = "users:stats";
    private static readonly ConcurrentDictionary<string, byte> _listKeys = new();

    public UsersController(UsersDbContext db, ICacheService cache, IHttpClientFactory http,
        IConfiguration config, ILogger<UsersController> logger)
    {
        _db                = db;
        _cache             = cache;
        _http              = http;
        _logger            = logger;
        _keycloakBaseUrl   = (config["Keycloak:BaseUrl"]      ?? "http://localhost:8090").TrimEnd('/');
        _keycloakRealm     = config["Keycloak:Realm"]         ?? "gestionproduits";
        _keycloakAdminUser = config["Keycloak:AdminUser"]     ?? "admin";
        _keycloakAdminPass = config["Keycloak:AdminPassword"] ?? "admin";
    }

    [HttpGet("me")]
    public async Task<ActionResult<UserDto>> GetMe()
    {
        var user = await GetCurrentUser();
        return user is null ? Unauthorized() : Ok(ToDto(user));
    }

    [HttpPut("me")]
    public async Task<ActionResult<UserDto>> UpdateMe(UpdateProfileDto dto)
    {
        var user = await GetCurrentUser();
        if (user is null) return Unauthorized();

        user.FirstName = dto.FirstName.Trim();
        user.LastName  = dto.LastName.Trim();
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return Ok(ToDto(user));
    }

    [HttpPut("me/password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordDto dto)
    {
        var user = await GetCurrentUser();
        if (user is null) return Unauthorized();

        if (user.PasswordHash == "keycloak-managed")
            return BadRequest(new { message = "Le changement de mot de passe doit se faire via le portail Keycloak (http://localhost:8090)" });

        if (!BCrypt.Net.BCrypt.Verify(dto.CurrentPassword, user.PasswordHash))
            return BadRequest(new { message = "Mot de passe actuel incorrect" });

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.NewPassword);
        user.UpdatedAt    = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return NoContent();
    }

    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<PagedResultDto<UserDto>>> GetAll(
        [FromQuery] int    page     = 1,
        [FromQuery] int    pageSize = 10,
        [FromQuery] string search   = "",
        [FromQuery] string role     = "")
    {
        var cacheKey = $"users:list:p{page}:s{pageSize}:q{search}:r{role}";
        var cached   = await _cache.GetAsync<PagedResultDto<UserDto>>(cacheKey);
        if (cached is not null) return Ok(cached);

        var query = _db.Users.AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(u =>
                u.FirstName.Contains(search) ||
                u.LastName.Contains(search)  ||
                u.Email.Contains(search));

        if (!string.IsNullOrWhiteSpace(role))
            query = query.Where(u => u.Role == role);

        var total      = await query.CountAsync();
        var users      = await query.OrderByDescending(u => u.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        int totalPages = (int)Math.Ceiling((double)total / pageSize);
        var result     = new PagedResultDto<UserDto>(users.Select(ToDto), total, page, pageSize, totalPages);

        _listKeys[cacheKey] = 0;
        await _cache.SetAsync(cacheKey, result, TimeSpan.FromMinutes(3));
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<UserDto>> Create(CreateUserAdminDto dto)
    {
        var email     = dto.Email.ToLower().Trim();
        var firstName = dto.FirstName.Trim();
        var lastName  = dto.LastName.Trim();
        var role      = dto.Role ?? "User";

        if (await _db.Users.AnyAsync(u => u.Email == email))
            return Conflict(new { message = "Email déjà utilisé" });

        var userId = Guid.NewGuid();

        // Créer l'utilisateur dans Keycloak
        var adminToken = await GetKeycloakAdminTokenAsync();
        if (adminToken is not null)
        {
            var created = await CreateKeycloakUserAsync(adminToken, userId, firstName, lastName, email, dto.Password);
            if (!created)
                return Conflict(new { message = "Email déjà utilisé dans Keycloak ou erreur Keycloak" });
        }
        else
        {
            _logger.LogWarning("Impossible d'obtenir le token admin Keycloak — utilisateur {Id} créé en local seulement", userId);
        }

        var user = new User
        {
            Id           = userId,
            FirstName    = firstName,
            LastName     = lastName,
            Email        = email,
            PasswordHash = "keycloak-managed",
            Role         = role
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        await InvalidateUserCacheAsync();

        return CreatedAtAction(nameof(GetAll), new { id = user.Id }, ToDto(user));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<UserDto>> Update(Guid id, UpdateUserAdminDto dto)
    {
        var user = await _db.Users.FindAsync(id);
        if (user is null) return NotFound();

        user.FirstName = dto.FirstName.Trim();
        user.LastName  = dto.LastName.Trim();
        user.Role      = dto.Role;
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await InvalidateUserCacheAsync();

        return Ok(ToDto(user));
    }

    [HttpPatch("{id:guid}/toggle-active")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<UserDto>> ToggleActive(Guid id)
    {
        var user = await _db.Users.FindAsync(id);
        if (user is null) return NotFound();

        user.IsActive  = !user.IsActive;
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await InvalidateUserCacheAsync();

        return Ok(ToDto(user));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id)
    {
        if (id == GetCurrentUserId())
            return BadRequest(new { message = "Impossible de supprimer votre propre compte" });

        var user = await _db.Users.FindAsync(id);
        if (user is null) return NotFound();

        _db.Users.Remove(user);
        await _db.SaveChangesAsync();
        await InvalidateUserCacheAsync();

        return NoContent();
    }

    [HttpGet("stats")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<DashboardStatsDto>> GetStats()
    {
        var cached = await _cache.GetAsync<DashboardStatsDto>(StatsCacheKey);
        if (cached is not null) return Ok(cached);

        var today = DateTime.UtcNow.Date;
        var stats = new DashboardStatsDto(
            Total:    await _db.Users.CountAsync(),
            Active:   await _db.Users.CountAsync(u => u.IsActive),
            Inactive: await _db.Users.CountAsync(u => !u.IsActive),
            Admins:   await _db.Users.CountAsync(u => u.Role == "Admin"),
            NewToday: await _db.Users.CountAsync(u => u.CreatedAt >= today));

        await _cache.SetAsync(StatsCacheKey, stats, TimeSpan.FromMinutes(5));
        return Ok(stats);
    }

    // ── Keycloak Admin helpers ─────────────────────────────────────────────

    private async Task<string?> GetKeycloakAdminTokenAsync()
    {
        try
        {
            using var client = _http.CreateClient("keycloak");
            var res = await client.PostAsync(
                $"{_keycloakBaseUrl}/realms/master/protocol/openid-connect/token",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "password",
                    ["client_id"]  = "admin-cli",
                    ["username"]   = _keycloakAdminUser,
                    ["password"]   = _keycloakAdminPass
                }));
            if (!res.IsSuccessStatusCode) return null;
            var token = await res.Content.ReadFromJsonAsync<KeycloakTokenResponse>();
            return token?.AccessToken;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Keycloak admin token non disponible");
            return null;
        }
    }

    private async Task<bool> CreateKeycloakUserAsync(string adminToken, Guid userId,
        string firstName, string lastName, string email, string password)
    {
        try
        {
            using var client = _http.CreateClient("keycloak");

            var payload = new
            {
                id           = userId.ToString(),
                username     = email,
                email,
                firstName,
                lastName,
                enabled      = true,
                emailVerified = true,
                credentials  = new[] { new { type = "password", value = password, temporary = false } }
            };

            using var req = new HttpRequestMessage(HttpMethod.Post,
                $"{_keycloakBaseUrl}/admin/realms/{_keycloakRealm}/users");
            req.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", adminToken);
            req.Content = JsonContent.Create(payload);

            var res = await client.SendAsync(req);
            if (!res.IsSuccessStatusCode) return false;

            // Assigner le rôle "User"
            await AssignKeycloakRoleAsync(client, adminToken, userId.ToString(), "User");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Erreur création Keycloak pour {Email}", email);
            return false;
        }
    }

    private async Task AssignKeycloakRoleAsync(HttpClient client, string adminToken,
        string userId, string roleName)
    {
        try
        {
            using var roleReq = new HttpRequestMessage(HttpMethod.Get,
                $"{_keycloakBaseUrl}/admin/realms/{_keycloakRealm}/roles/{roleName}");
            roleReq.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", adminToken);

            var roleRes = await client.SendAsync(roleReq);
            if (!roleRes.IsSuccessStatusCode) return;

            var role = await roleRes.Content.ReadFromJsonAsync<KeycloakRoleDto>();
            if (role is null) return;

            using var assignReq = new HttpRequestMessage(HttpMethod.Post,
                $"{_keycloakBaseUrl}/admin/realms/{_keycloakRealm}/users/{userId}/role-mappings/realm");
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

    // ── Private helpers ────────────────────────────────────────────────────

    private async Task InvalidateUserCacheAsync()
    {
        var keys = _listKeys.Keys.ToList();
        _listKeys.Clear();
        await Task.WhenAll(
            _cache.RemoveAsync(StatsCacheKey),
            Task.WhenAll(keys.Select(k => _cache.RemoveAsync(k))));
    }

    private async Task<User?> GetCurrentUser()
        => await _db.Users.FindAsync(GetCurrentUserId());

    private Guid GetCurrentUserId()
    {
        var value = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                 ?? User.FindFirst("sub")?.Value;
        return Guid.Parse(value!);
    }

    private static UserDto ToDto(User u) =>
        new(u.Id, u.FirstName, u.LastName, u.Email, u.Role, u.IsActive, u.CreatedAt);
}

file class KeycloakTokenResponse
{
    [JsonPropertyName("access_token")] public string AccessToken { get; set; } = "";
}

file class KeycloakRoleDto
{
    [JsonPropertyName("id")]         public string Id         { get; set; } = "";
    [JsonPropertyName("name")]       public string Name       { get; set; } = "";
    [JsonPropertyName("composite")]  public bool   Composite  { get; set; }
    [JsonPropertyName("clientRole")] public bool   ClientRole { get; set; }
}
