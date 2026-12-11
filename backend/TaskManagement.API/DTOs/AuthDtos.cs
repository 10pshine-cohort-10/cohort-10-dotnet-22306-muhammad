using System.ComponentModel.DataAnnotations;

namespace TaskManagement.API.DTOs;

public record RegisterRequest(
    [Required] string FullName,
    [Required, EmailAddress] string Email,
    [Required, MinLength(6)] string Password
);

public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password
);

public record AuthResponse(
    string Token,
    string FullName,
    string Email,
    string Role
);

public record UserProfileResponse(
    int Id,
    string FullName,
    string Email,
    string Role,
    DateTimeOffset CreatedAt
);
