namespace GestionProduits.Users.Api.Models.DTOs;

public record UserDto(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    string Role,
    bool IsActive,
    DateTime CreatedAt);

public record UpdateProfileDto(string FirstName, string LastName);
public record ChangePasswordDto(string CurrentPassword, string NewPassword);
public record CreateUserAdminDto(string FirstName, string LastName, string Email, string Password, string Role = "User");
public record UpdateUserAdminDto(string FirstName, string LastName, string Role);
public record DashboardStatsDto(int Total, int Active, int Inactive, int Admins, int NewToday);
public record PagedResultDto<T>(IEnumerable<T> Items, int TotalCount, int Page, int PageSize, int TotalPages);

public record ProfileSyncDto(Guid Id, string FirstName, string LastName, string Email, string Role, bool IsActive, DateTime CreatedAt);
