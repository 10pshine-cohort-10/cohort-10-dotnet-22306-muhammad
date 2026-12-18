using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using TaskManagement.API.Controllers;
using TaskManagement.API.DTOs;
using TaskManagement.API.Models;

namespace TaskManagement.Tests.Controllers;

public class DashboardControllerTests
{
    [Fact]
    public async Task GetStats_AdminGetsAllCounts_UserGetsScopedCounts()
    {
        using var db = TestDb.Create();
        var admin = new User { FullName = "Admin", Email = "admin@example.com", PasswordHash = "h", Role = "Admin" };
        var user = new User { FullName = "User", Email = "user@example.com", PasswordHash = "h", Role = "RegularUser" };
        var other = new User { FullName = "Other", Email = "other@example.com", PasswordHash = "h", Role = "RegularUser" };
        db.Users.AddRange(admin, user, other);
        await db.SaveChangesAsync();

        db.Tasks.AddRange(
            new TaskItem { Title = "T1", Category = "Work", CreatedByUserId = user.Id, AssignedToUserId = user.Id, Status = TaskItemStatus.Pending },
            new TaskItem { Title = "T2", Category = "Work", CreatedByUserId = user.Id, AssignedToUserId = user.Id, Status = TaskItemStatus.InProgress },
            new TaskItem { Title = "T3", Category = "Work", CreatedByUserId = other.Id, AssignedToUserId = other.Id, Status = TaskItemStatus.Completed },
            new TaskItem { Title = "T4", Category = "Work", CreatedByUserId = other.Id, AssignedToUserId = user.Id, Status = TaskItemStatus.Completed });
        await db.SaveChangesAsync();

        var adminController = new DashboardController(db);
        TestAuth.SetUser(adminController, admin.Id, admin.Email, "Admin", admin.FullName);
        var adminResult = await adminController.GetStats();
        var adminStats = adminResult.Result.Should().BeOfType<OkObjectResult>().Subject.Value.Should().BeOfType<DashboardStatsResponse>().Subject;
        adminStats.Total.Should().Be(4);
        adminStats.Pending.Should().Be(1);
        adminStats.InProgress.Should().Be(1);
        adminStats.Completed.Should().Be(2);
        adminStats.Scope.Should().Be("AllTasks");

        var userController = new DashboardController(db);
        TestAuth.SetUser(userController, user.Id, user.Email, "RegularUser", user.FullName);
        var userResult = await userController.GetStats();
        var userStats = userResult.Result.Should().BeOfType<OkObjectResult>().Subject.Value.Should().BeOfType<DashboardStatsResponse>().Subject;
        userStats.Total.Should().Be(3);
        userStats.Pending.Should().Be(1);
        userStats.InProgress.Should().Be(1);
        userStats.Completed.Should().Be(1);
        userStats.Scope.Should().Be("UserTasks");
    }
}
