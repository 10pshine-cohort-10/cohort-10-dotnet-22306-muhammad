using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using TaskManagement.API.Controllers;
using TaskManagement.API.DTOs;
using TaskManagement.API.Models;

namespace TaskManagement.Tests.Controllers;

public class TasksControllerTests
{
    private static TasksController CreateController(TaskManagement.API.Data.AppDbContext db)
        => new(db, NullLogger<TasksController>.Instance);

    private static async Task<(User admin, User user, User other)> SeedUsersAsync(TaskManagement.API.Data.AppDbContext db)
    {
        var admin = new User { FullName = "Admin", Email = "admin@example.com", PasswordHash = "h", Role = "Admin" };
        var user = new User { FullName = "User", Email = "user@example.com", PasswordHash = "h", Role = "RegularUser" };
        var other = new User { FullName = "Other", Email = "other@example.com", PasswordHash = "h", Role = "RegularUser" };
        db.Users.AddRange(admin, user, other);
        await db.SaveChangesAsync();
        return (admin, user, other);
    }

    [Fact]
    public async Task GetTasks_AdminSeesAll_UserSeesOwnOrAssigned()
    {
        using var db = TestDb.Create();
        var (admin, user, other) = await SeedUsersAsync(db);
        db.Tasks.AddRange(
            new TaskItem { Title = "A", Category = "Work", CreatedByUserId = user.Id, AssignedToUserId = user.Id },
            new TaskItem { Title = "B", Category = "Work", CreatedByUserId = other.Id, AssignedToUserId = other.Id },
            new TaskItem { Title = "C", Category = "Work", CreatedByUserId = other.Id, AssignedToUserId = user.Id });
        await db.SaveChangesAsync();

        var adminController = CreateController(db);
        TestAuth.SetUser(adminController, admin.Id, admin.Email, "Admin", admin.FullName);
        var adminResult = await adminController.GetTasks(null, null, null, null);
        var adminTasks = adminResult.Result.Should().BeOfType<OkObjectResult>().Subject.Value.Should().BeAssignableTo<IEnumerable<TaskResponse>>().Subject;
        adminTasks.Should().HaveCount(3);

        var userController = CreateController(db);
        TestAuth.SetUser(userController, user.Id, user.Email, "RegularUser", user.FullName);
        var userResult = await userController.GetTasks(null, null, null, null);
        var userTasks = userResult.Result.Should().BeOfType<OkObjectResult>().Subject.Value.Should().BeAssignableTo<IEnumerable<TaskResponse>>().Subject;
        userTasks.Should().HaveCount(2);
        userTasks.Select(t => t.Title).Should().BeEquivalentTo(new[] { "A", "C" });
    }

    [Fact]
    public async Task CreateTask_ValidRequest_ReturnsCreated()
    {
        using var db = TestDb.Create();
        var (_, user, _) = await SeedUsersAsync(db);
        var controller = CreateController(db);
        TestAuth.SetUser(controller, user.Id, user.Email, user.Role, user.FullName);

        var result = await controller.CreateTask(new CreateTaskRequest("My Task", "desc", TaskPriority.High, "Work", null, user.Id));

        var created = result.Result.Should().BeOfType<CreatedAtActionResult>().Subject;
        var task = created.Value.Should().BeOfType<TaskResponse>().Subject;
        task.Title.Should().Be("My Task");
        task.CreatedByUserId.Should().Be(user.Id);
        task.Status.Should().Be(TaskItemStatus.Pending);
    }

    [Fact]
    public async Task CreateTask_InvalidAssignee_ReturnsBadRequest()
    {
        using var db = TestDb.Create();
        var (_, user, _) = await SeedUsersAsync(db);
        var controller = CreateController(db);
        TestAuth.SetUser(controller, user.Id, user.Email, user.Role, user.FullName);

        var result = await controller.CreateTask(new CreateTaskRequest("My Task", null, TaskPriority.Low, "Work", null, 9999));

        var bad = result.Result.Should().BeOfType<BadRequestObjectResult>().Subject;
        bad.Value.Should().BeOfType<ProblemDetails>();
    }

    [Fact]
    public async Task CreateTask_PastDueDate_ReturnsBadRequest()
    {
        using var db = TestDb.Create();
        var (_, user, _) = await SeedUsersAsync(db);
        var controller = CreateController(db);
        TestAuth.SetUser(controller, user.Id, user.Email, user.Role, user.FullName);

        var result = await controller.CreateTask(new CreateTaskRequest(
            "My Task",
            null,
            TaskPriority.Low,
            "Work",
            DateTime.UtcNow.AddDays(-1),
            user.Id));

        var bad = result.Result.Should().BeOfType<BadRequestObjectResult>().Subject;
        var problem = bad.Value.Should().BeOfType<ProblemDetails>().Subject;
        problem.Detail.Should().Be("Due date cannot be in the past.");
        db.Tasks.Should().BeEmpty();
    }

    [Fact]
    public async Task GetTaskById_OutOfScopeUser_ReturnsForbid()
    {
        using var db = TestDb.Create();
        var (_, user, other) = await SeedUsersAsync(db);
        var task = new TaskItem { Title = "Secret", Category = "Work", CreatedByUserId = other.Id, AssignedToUserId = other.Id };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();

        var controller = CreateController(db);
        TestAuth.SetUser(controller, user.Id, user.Email, user.Role, user.FullName);

        var result = await controller.GetTaskById(task.Id);

        result.Result.Should().BeOfType<ForbidResult>();
    }

    [Fact]
    public async Task UpdateTask_ChangesFields_AndReturnsOk()
    {
        using var db = TestDb.Create();
        var (_, user, _) = await SeedUsersAsync(db);
        var task = new TaskItem { Title = "Old", Category = "Work", CreatedByUserId = user.Id, AssignedToUserId = user.Id, Status = TaskItemStatus.Pending, Priority = TaskPriority.Low };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();

        var controller = CreateController(db);
        TestAuth.SetUser(controller, user.Id, user.Email, user.Role, user.FullName);

        var result = await controller.UpdateTask(task.Id, new UpdateTaskRequest("New", "d", TaskPriority.High, TaskItemStatus.InProgress, "Personal", null, user.Id));

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var updated = ok.Value.Should().BeOfType<TaskResponse>().Subject;
        updated.Title.Should().Be("New");
        updated.Status.Should().Be(TaskItemStatus.InProgress);
        updated.Priority.Should().Be(TaskPriority.High);
    }

    [Fact]
    public async Task UpdateTaskStatus_Valid_ReturnsOk()
    {
        using var db = TestDb.Create();
        var (_, user, _) = await SeedUsersAsync(db);
        var task = new TaskItem { Title = "Old", Category = "Work", CreatedByUserId = user.Id, AssignedToUserId = user.Id, Status = TaskItemStatus.Pending };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();

        var controller = CreateController(db);
        TestAuth.SetUser(controller, user.Id, user.Email, user.Role, user.FullName);

        var result = await controller.UpdateTaskStatus(task.Id, new UpdateTaskStatusRequest(TaskItemStatus.Completed));

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var updated = ok.Value.Should().BeOfType<TaskResponse>().Subject;
        updated.Status.Should().Be(TaskItemStatus.Completed);
    }

    [Fact]
    public async Task DeleteTask_NonCreatorNonAdmin_ReturnsForbid()
    {
        using var db = TestDb.Create();
        var (_, user, other) = await SeedUsersAsync(db);
        var task = new TaskItem { Title = "Old", Category = "Work", CreatedByUserId = other.Id, AssignedToUserId = user.Id };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();

        var controller = CreateController(db);
        TestAuth.SetUser(controller, user.Id, user.Email, user.Role, user.FullName);

        var result = await controller.DeleteTask(task.Id);

        result.Should().BeOfType<ForbidResult>();
        db.Tasks.Should().HaveCount(1);
    }

    [Fact]
    public async Task DeleteTask_Creator_ReturnsNoContent()
    {
        using var db = TestDb.Create();
        var (_, user, _) = await SeedUsersAsync(db);
        var task = new TaskItem { Title = "Old", Category = "Work", CreatedByUserId = user.Id };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();

        var controller = CreateController(db);
        TestAuth.SetUser(controller, user.Id, user.Email, user.Role, user.FullName);

        var result = await controller.DeleteTask(task.Id);

        result.Should().BeOfType<NoContentResult>();
        db.Tasks.Should().BeEmpty();
    }

    [Fact]
    public async Task GetTaskById_Missing_ReturnsNotFoundProblem()
    {
        using var db = TestDb.Create();
        var (_, user, _) = await SeedUsersAsync(db);
        var controller = CreateController(db);
        TestAuth.SetUser(controller, user.Id, user.Email, user.Role, user.FullName);

        var result = await controller.GetTaskById(12345);

        var notFound = result.Result.Should().BeOfType<NotFoundObjectResult>().Subject;
        notFound.Value.Should().BeOfType<ProblemDetails>();
    }
    [Fact]
    public async Task UpdateTask_PreservesExistingOverdueDate_ReturnsOk()
    {
        using var db = TestDb.Create();
        var (_, user, _) = await SeedUsersAsync(db);

        var yesterday = DateTime.UtcNow.Date.AddDays(-1);
        var task = new TaskItem
        {
            Title = "Original Overdue Task",
            Category = "Work",
            Priority = TaskPriority.Medium,
            Status = TaskItemStatus.Pending,
            DueDate = yesterday,
            CreatedByUserId = user.Id
        };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();

        var controller = CreateController(db);
        TestAuth.SetUser(controller, user.Id, user.Email, user.Role, user.FullName);

        var result = await controller.UpdateTask(
            task.Id,
            new UpdateTaskRequest("Updated Overdue Task", "Updated while keeping past due date", TaskPriority.High, TaskItemStatus.InProgress, "Work", yesterday, null));

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var updated = ok.Value.Should().BeOfType<TaskResponse>().Subject;
        updated.Title.Should().Be("Updated Overdue Task");
        updated.DueDate!.Value.Date.Should().Be(yesterday);
    }

    [Fact]
    public async Task UpdateTask_ChangedToPastDueDate_ReturnsBadRequest()
    {
        using var db = TestDb.Create();
        var (_, user, _) = await SeedUsersAsync(db);

        var tomorrow = DateTime.UtcNow.Date.AddDays(1);
        var yesterday = DateTime.UtcNow.Date.AddDays(-1);
        var task = new TaskItem
        {
            Title = "Future Task",
            Category = "Work",
            Priority = TaskPriority.Medium,
            Status = TaskItemStatus.Pending,
            DueDate = tomorrow,
            CreatedByUserId = user.Id
        };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();

        var controller = CreateController(db);
        TestAuth.SetUser(controller, user.Id, user.Email, user.Role, user.FullName);

        var result = await controller.UpdateTask(
            task.Id,
            new UpdateTaskRequest("Future Task", null, TaskPriority.Medium, TaskItemStatus.Pending, "Work", yesterday, null));

        var bad = result.Result.Should().BeOfType<BadRequestObjectResult>().Subject;
        var problem = bad.Value.Should().BeOfType<ProblemDetails>().Subject;
        problem.Detail.Should().Be("Due date cannot be in the past.");
    }
}
