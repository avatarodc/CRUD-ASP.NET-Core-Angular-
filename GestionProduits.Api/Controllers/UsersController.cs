using System.Collections.Concurrent;
using System.Security.Claims;
using GestionProduits.Api.Data;
using GestionProduits.Api.Models.DTOs;
using GestionProduits.Api.Models.Entities;
using GestionProduits.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionProduits.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/users")]
public class UsersController : ControllerBase
{
    private readonly AppDbContext    _db;
    private readonly ITokenService   _tokens;
    private readonly ICacheService   _cache;

    private const string StatsCacheKey = "users:stats";

    // Registre statique des clés de liste en cache (survit à la durée de vie du contrôleur)
    // Permet d'invalider toutes les pages paginées sans avoir besoin d'un SCAN Redis
    private static readonly ConcurrentDictionary<string, byte> _listKeys = new();

    public UsersController(AppDbContext db, ITokenService tokens, ICacheService cache)
    {
        _db    = db;
        _tokens = tokens;
        _cache  = cache;
    }

    // ── Profil personnel ─────────────────────────────────────────────────
    // Pas de cache : requête ultra-rapide par clé primaire, données personnelles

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

        if (!BCrypt.Net.BCrypt.Verify(dto.CurrentPassword, user.PasswordHash))
            return BadRequest(new { message = "Mot de passe actuel incorrect" });

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.NewPassword);
        user.UpdatedAt    = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return NoContent();
    }

    // ── Admin : CRUD utilisateurs ─────────────────────────────────────────

    // Clé composite : chaque combinaison de filtres a sa propre entrée Redis
    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<PagedResultDto<UserDto>>> GetAll(
        [FromQuery] int    page     = 1,
        [FromQuery] int    pageSize = 10,
        [FromQuery] string search   = "",
        [FromQuery] string role     = "")
    {
        var cacheKey = $"users:list:p{page}:s{pageSize}:q{search}:r{role}";

        var cached = await _cache.GetAsync<PagedResultDto<UserDto>>(cacheKey);
        if (cached is not null) return Ok(cached);

        var query = _db.Users.AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(u =>
                u.FirstName.Contains(search) ||
                u.LastName.Contains(search)  ||
                u.Email.Contains(search));

        if (!string.IsNullOrWhiteSpace(role))
            query = query.Where(u => u.Role == role);

        var total = await query.CountAsync();
        var users = await query
            .OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        int totalPages = (int)Math.Ceiling((double)total / pageSize);
        var result = new PagedResultDto<UserDto>(users.Select(ToDto), total, page, pageSize, totalPages);

        // Enregistrer la clé pour pouvoir l'invalider plus tard
        _listKeys[cacheKey] = 0;
        await _cache.SetAsync(cacheKey, result, TimeSpan.FromMinutes(3));

        return Ok(result);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<UserDto>> Create(CreateUserAdminDto dto)
    {
        if (await _db.Users.AnyAsync(u => u.Email == dto.Email.ToLower()))
            return Conflict(new { message = "Email déjà utilisé" });

        var user = new User
        {
            FirstName    = dto.FirstName.Trim(),
            LastName     = dto.LastName.Trim(),
            Email        = dto.Email.ToLower().Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password),
            Role         = dto.Role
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
        var currentId = GetCurrentUserId();
        if (id == currentId)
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
            NewToday: await _db.Users.CountAsync(u => u.CreatedAt >= today)
        );

        await _cache.SetAsync(StatsCacheKey, stats, TimeSpan.FromMinutes(5));
        return Ok(stats);
    }

    // ── Helpers ───────────────────────────────────────────────────────────

    // Invalide stats + toutes les pages de liste connues en parallèle
    private async Task InvalidateUserCacheAsync()
    {
        var keys = _listKeys.Keys.ToList();
        _listKeys.Clear();

        await Task.WhenAll(
            _cache.RemoveAsync(StatsCacheKey),
            Task.WhenAll(keys.Select(k => _cache.RemoveAsync(k)))
        );
    }

    private async Task<User?> GetCurrentUser()
    {
        var id = GetCurrentUserId();
        return await _db.Users.FindAsync(id);
    }

    private Guid GetCurrentUserId()
    {
        var value = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                 ?? User.FindFirst("sub")?.Value;
        return Guid.Parse(value!);
    }

    private static UserDto ToDto(User u) =>
        new(u.Id, u.FirstName, u.LastName, u.Email, u.Role, u.IsActive, u.CreatedAt);
}
