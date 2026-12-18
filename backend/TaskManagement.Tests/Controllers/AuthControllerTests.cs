using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TaskManagement.API.Controllers;
using TaskManagement.API.Data;
using TaskManagement.API.DTOs;
using TaskManagement.API.Models;

namespace TaskManagement.Tests.Controllers;

public class AuthControllerTests
{
    // Dummy signing key for unit tests only (not a real secret).
    private const string TestJwtSigningKey = "TEST_ONLY_NOT_A_REAL_SECRET_1234567890";

    private static AuthController CreateController(AppDbContext db)
    {
        var jwt = new JwtSettings(TestJwtSigningKey, "TaskManagementAPI", "TaskManagementClient");
        return new AuthController(db, jwt, NullLogger<AuthController>.Instance);
    }

    [Fact]
    public async Task Register_CreatesRegularUser_AndReturnsToken()
    {
        using var db = TestDb.Create();
        var controller = CreateController(db);

        var result = await controller.Register(new RegisterRequest("Alice", "alice@example.com", "Password1!"));

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var response = ok.Value.Should().BeOfType<AuthResponse>().Subject;
        response.Email.Should().Be("alice@example.com");
        response.Role.Should().Be("RegularUser");
        response.Token.Should().NotBeNullOrWhiteSpace();

        var saved = await db.Users.SingleAsync(u => u.Email == "alice@example.com");
        saved.Role.Should().Be("RegularUser");
        saved.PasswordHash.Should().NotBe("Password1!");
    }

    [Fact]
    public async Task Register_DuplicateEmail_ReturnsConflict()
    {
        using var db = TestDb.Create();
        db.Users.Add(new User { FullName = "Existing", Email = "alice@example.com", PasswordHash = "hash", Role = "RegularUser" });
        await db.SaveChangesAsync();
        var controller = CreateController(db);

        var result = await controller.Register(new RegisterRequest("Alice", "alice@example.com", "Password1!"));

        result.Should().BeOfType<ConflictObjectResult>();
    }

    [Fact]
    public async Task Register_TooLongPassword_ReturnsBadRequest()
    {
        using var db = TestDb.Create();
        var controller = CreateController(db);
        var longPassword = new string('a', 73);

        var result = await controller.Register(new RegisterRequest("Alice", "alice2@example.com", longPassword));

        result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task Login_ValidCredentials_ReturnsToken()
    {
        using var db = TestDb.Create();
        db.Users.Add(new User
        {
            FullName = "Alice",
            Email = "alice@example.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Password1!"),
            Role = "RegularUser"
        });
        await db.SaveChangesAsync();
        var controller = CreateController(db);

        var result = await controller.Login(new LoginRequest("alice@example.com", "Password1!"));

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var response = ok.Value.Should().BeOfType<AuthResponse>().Subject;
        response.Token.Should().NotBeNullOrWhiteSpace();
        response.Role.Should().Be("RegularUser");
    }

    [Fact]
    public async Task Login_InvalidCredentials_ReturnsUnauthorized()
    {
        using var db = TestDb.Create();
        db.Users.Add(new User
        {
            FullName = "Alice",
            Email = "alice@example.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Password1!"),
            Role = "RegularUser"
        });
        await db.SaveChangesAsync();
        var controller = CreateController(db);

        var result = await controller.Login(new LoginRequest("alice@example.com", "wrong"));

        result.Should().BeOfType<UnauthorizedObjectResult>();
    }

    [Fact]
    public async Task PromoteToAdmin_AdminPromotesUser_ReturnsOk()
    {
        using var db = TestDb.Create();
        var admin = new User { FullName = "Admin", Email = "admin@example.com", PasswordHash = "hash", Role = "Admin" };
        var user = new User { FullName = "User", Email = "user@example.com", PasswordHash = "hash", Role = "RegularUser" };
        db.Users.AddRange(admin, user);
        await db.SaveChangesAsync();

        var controller = CreateController(db);
        TestAuth.SetUser(controller, admin.Id, admin.Email, admin.Role, admin.FullName);

        var result = await controller.PromoteToAdmin(user.Id);

        result.Should().BeOfType<OkObjectResult>();
        (await db.Users.FindAsync(user.Id))!.Role.Should().Be("Admin");
    }

    [Fact]
    public async Task PromoteToAdmin_TargetMissing_ReturnsNotFound()
    {
        using var db = TestDb.Create();
        var admin = new User { FullName = "Admin", Email = "admin@example.com", PasswordHash = "hash", Role = "Admin" };
        db.Users.Add(admin);
        await db.SaveChangesAsync();

        var controller = CreateController(db);
        TestAuth.SetUser(controller, admin.Id, admin.Email, admin.Role, admin.FullName);

        var result = await controller.PromoteToAdmin(999);

        result.Should().BeOfType<NotFoundObjectResult>();
    }

    [Fact]
    public async Task Me_ReturnsCurrentUserProfile()
    {
        using var db = TestDb.Create();
        var user = new User { FullName = "Alice", Email = "alice@example.com", PasswordHash = "hash", Role = "RegularUser" };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var controller = CreateController(db);
        TestAuth.SetUser(controller, user.Id, user.Email, user.Role, user.FullName);

        var result = await controller.Me();

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var profile = ok.Value.Should().BeOfType<UserProfileResponse>().Subject;
        profile.Email.Should().Be("alice@example.com");
        profile.Id.Should().Be(user.Id);
    }
}
