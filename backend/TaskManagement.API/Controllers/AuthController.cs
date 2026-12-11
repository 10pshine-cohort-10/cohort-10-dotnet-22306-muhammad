using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using TaskManagement.API.Data;
using TaskManagement.API.DTOs;
using TaskManagement.API.Models;

namespace TaskManagement.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly JwtSettings _jwtSettings;
    private readonly ILogger<AuthController> _logger;

    public AuthController(AppDbContext db, JwtSettings jwtSettings, ILogger<AuthController> logger)
    {
        _db = db;
        _jwtSettings = jwtSettings;
        _logger = logger;
    }
    private static bool ExceedsBcryptMaxBytes(string password) =>
        Encoding.UTF8.GetByteCount(password) > 72;

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest req)
    {
        if (req is null)
        {
            return BadRequest(new ProblemDetails { Title = "Bad Request", Detail = "Request body is required.", Status = StatusCodes.Status400BadRequest });
        }

        if (string.IsNullOrWhiteSpace(req.FullName) || string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.Password))
        {
            return BadRequest(new ProblemDetails { Title = "Bad Request", Detail = "Full name, email, and password are required.", Status = StatusCodes.Status400BadRequest });
        }

        if (ExceedsBcryptMaxBytes(req.Password))
        {
            _logger.LogWarning("Registration rejected: password exceeds 72 UTF-8 bytes for {Email}", req.Email);
            return BadRequest(new ProblemDetails { Title = "Bad Request", Detail = "Password must not exceed 72 bytes in UTF-8 encoding.", Status = StatusCodes.Status400BadRequest });
        }

        if (await _db.Users.AnyAsync(u => u.Email == req.Email))
        {
            _logger.LogWarning("Registration rejected: email {Email} is already registered", req.Email);
            return Conflict(new ProblemDetails { Title = "Conflict", Detail = "Email already registered.", Status = StatusCodes.Status409Conflict });
        }

        // Always assign RegularUser on public self-registration
        var user = new User
        {
            FullName = req.FullName,
            Email = req.Email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password),
            Role = "RegularUser"
        };

        _db.Users.Add(user);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            _logger.LogWarning(ex, "Registration race condition: duplicate email {Email}", req.Email);
            return Conflict(new ProblemDetails { Title = "Conflict", Detail = "Email already registered.", Status = StatusCodes.Status409Conflict });
        }

        _logger.LogInformation("New user registered: {Email} (UserId: {UserId}, Role: {Role})", user.Email, user.Id, user.Role);

        var token = GenerateJwt(user);
        return Ok(new AuthResponse(token, user.FullName, user.Email, user.Role));
    }

    [Authorize(Roles = "Admin")]
    [HttpPatch("users/{userId:int}/promote")]
    public async Task<IActionResult> PromoteToAdmin(int userId)
    {
        if (userId <= 0)
        {
            return BadRequest(new ProblemDetails { Title = "Bad Request", Detail = "A valid user ID is required.", Status = StatusCodes.Status400BadRequest });
        }

        var user = await _db.Users.FindAsync(userId);
        if (user is null)
        {
            _logger.LogWarning("Admin promotion failed: target UserId {UserId} not found", userId);
            return NotFound(new ProblemDetails { Title = "Resource Not Found", Detail = "User not found.", Status = StatusCodes.Status404NotFound });
        }

        user.Role = "Admin";
        await _db.SaveChangesAsync();

        var adminEmail = User.FindFirstValue(JwtRegisteredClaimNames.Email) ?? User.Identity?.Name ?? "UnknownAdmin";
        _logger.LogInformation("User {TargetEmail} (UserId: {UserId}) promoted to Admin by {AdminEmail}", user.Email, user.Id, adminEmail);

        return Ok(new { message = $"{user.Email} promoted to Admin." });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest req)
    {
        if (req is null)
        {
            return BadRequest(new ProblemDetails { Title = "Bad Request", Detail = "Request body is required.", Status = StatusCodes.Status400BadRequest });
        }

        if (string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.Password))
        {
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = "Invalid email or password.", Status = StatusCodes.Status401Unauthorized });
        }

        if (ExceedsBcryptMaxBytes(req.Password))
        {
            _logger.LogWarning("Failed login attempt: password exceeds 72 UTF-8 bytes for {Email}", req.Email);
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = "Invalid email or password.", Status = StatusCodes.Status401Unauthorized });
        }
        
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == req.Email);
        if (user is null || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
        {
            _logger.LogWarning("Failed login attempt for email {Email}", req.Email);
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = "Invalid email or password.", Status = StatusCodes.Status401Unauthorized });
        }

        _logger.LogInformation("User {Email} (UserId: {UserId}, Role: {Role}) logged in successfully", user.Email, user.Id, user.Role);

        var token = GenerateJwt(user);
        return Ok(new AuthResponse(token, user.FullName, user.Email, user.Role));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<UserProfileResponse>> Me()
    {
        var sub = User.FindFirstValue(JwtRegisteredClaimNames.Sub)
                  ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(sub, out var userId))
        {
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = "Invalid user token.", Status = StatusCodes.Status401Unauthorized });
        }

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null)
        {
            return NotFound(new ProblemDetails { Title = "Resource Not Found", Detail = "User not found.", Status = StatusCodes.Status404NotFound });
        }

return Ok(new UserProfileResponse(
            user.Id,
            user.FullName,
            user.Email,
            user.Role,
            new DateTimeOffset(DateTime.SpecifyKind(user.CreatedAt, DateTimeKind.Utc))));
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("admin-check")]
    public IActionResult AdminOnly() => Ok(new { message = "Welcome, Admin!" });

    private string GenerateJwt(User user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Key));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Role, user.Role)
        };

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(4),
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}