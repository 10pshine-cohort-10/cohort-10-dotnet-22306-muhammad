using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskManagement.API.Data;
using TaskManagement.API.DTOs;
using TaskManagement.API.Models;

namespace TaskManagement.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class TasksController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ILogger<TasksController> _logger;

    public TasksController(AppDbContext db, ILogger<TasksController> logger)
    {
        _db = db;
        _logger = logger;
    }

    private bool TryGetCurrentUserId(out int userId)
    {
        var sub = User.FindFirstValue(JwtRegisteredClaimNames.Sub)
                  ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(sub, out userId);
    }

    private static bool IsValidEnum<TEnum>(TEnum value) where TEnum : struct, Enum =>
        Enum.IsDefined(value);

    private bool IsAdmin() => User.IsInRole("Admin");

    [HttpGet]
    public async Task<ActionResult<IEnumerable<TaskResponse>>> GetTasks(
        [FromQuery] TaskItemStatus? status,
        [FromQuery] TaskPriority? priority,
        [FromQuery] string? category,
        [FromQuery] string? search)
    {
        if (!TryGetCurrentUserId(out var currentUserId))
        {
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = "Invalid user token.", Status = StatusCodes.Status401Unauthorized });
        }

        if (status.HasValue && !IsValidEnum(status.Value))
        {
            return BadRequest(new ProblemDetails { Title = "Bad Request", Detail = "Invalid status filter.", Status = StatusCodes.Status400BadRequest });
        }

        if (priority.HasValue && !IsValidEnum(priority.Value))
        {
            return BadRequest(new ProblemDetails { Title = "Bad Request", Detail = "Invalid priority filter.", Status = StatusCodes.Status400BadRequest });
        }

        var query = _db.Tasks
            .AsNoTracking()
            .Include(t => t.CreatedByUser)
            .Include(t => t.AssignedToUser)
            .AsQueryable();

        if (!IsAdmin())
        {
            query = query.Where(t => t.CreatedByUserId == currentUserId || t.AssignedToUserId == currentUserId);
        }

        if (status.HasValue)
            query = query.Where(t => t.Status == status.Value);

        if (priority.HasValue)
            query = query.Where(t => t.Priority == priority.Value);

        if (!string.IsNullOrWhiteSpace(category))
        {
            var cat = category.Trim().ToLower();
            query = query.Where(t => t.Category.ToLower() == cat);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(t =>
                t.Title.ToLower().Contains(term) ||
                (t.Description != null && t.Description.ToLower().Contains(term)) ||
                t.Category.ToLower().Contains(term));
        }

        var tasks = await query
            .OrderByDescending(t => t.Priority)
            .ThenBy(t => t.DueDate ?? DateTime.MaxValue)
            .ThenByDescending(t => t.CreatedAt)
            .Select(t => MapToResponse(t))
            .ToListAsync();

        return Ok(tasks);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TaskResponse>> GetTaskById(int id)
    {
        if (!TryGetCurrentUserId(out var currentUserId))
        {
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = "Invalid user token.", Status = StatusCodes.Status401Unauthorized });
        }

        var task = await _db.Tasks
            .AsNoTracking()
            .Include(t => t.CreatedByUser)
            .Include(t => t.AssignedToUser)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (task is null)
        {
            return NotFound(new ProblemDetails { Title = "Resource Not Found", Detail = $"Task with ID {id} was not found.", Status = StatusCodes.Status404NotFound });
        }

        if (!IsAdmin() && task.CreatedByUserId != currentUserId && task.AssignedToUserId != currentUserId)
        {
            return Forbid();
        }

        return Ok(MapToResponse(task));
    }

    [HttpPost]
    public async Task<ActionResult<TaskResponse>> CreateTask(CreateTaskRequest req)
    {
        if (req is null)
        {
            return BadRequest(new ProblemDetails { Title = "Bad Request", Detail = "Request body is required.", Status = StatusCodes.Status400BadRequest });
        }

        if (!TryGetCurrentUserId(out var currentUserId))
        {
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = "Invalid user token.", Status = StatusCodes.Status401Unauthorized });
        }

        if (!IsValidEnum(req.Priority))
        {
            return BadRequest(new ProblemDetails { Title = "Bad Request", Detail = "Invalid priority.", Status = StatusCodes.Status400BadRequest });
        }

        if (string.IsNullOrWhiteSpace(req.Title) || string.IsNullOrWhiteSpace(req.Category))
        {
            return BadRequest(new ProblemDetails { Title = "Bad Request", Detail = "Title and Category are required.", Status = StatusCodes.Status400BadRequest });
        }

        if (req.DueDate.HasValue && req.DueDate.Value.Date < DateTime.UtcNow.Date)
        {
            return BadRequest(new ProblemDetails { Title = "Bad Request", Detail = "Due date cannot be in the past.", Status = StatusCodes.Status400BadRequest });
        }

        if (req.AssignedToUserId.HasValue && !await _db.Users.AnyAsync(u => u.Id == req.AssignedToUserId.Value))
        {
            return BadRequest(new ProblemDetails { Title = "Bad Request", Detail = $"Assigned user with ID {req.AssignedToUserId.Value} does not exist.", Status = StatusCodes.Status400BadRequest });
        }

        var task = new TaskItem
        {
            Title = req.Title.Trim(),
            Description = req.Description?.Trim(),
            Priority = req.Priority,
            Status = TaskItemStatus.Pending,
            Category = req.Category.Trim(),
            DueDate = req.DueDate,
            CreatedByUserId = currentUserId,
            AssignedToUserId = req.AssignedToUserId
        };

        _db.Tasks.Add(task);
        await _db.SaveChangesAsync();

        var createdTask = await _db.Tasks
            .AsNoTracking()
            .Include(t => t.CreatedByUser)
            .Include(t => t.AssignedToUser)
            .FirstAsync(t => t.Id == task.Id);

        _logger.LogInformation(
            "Task {TaskId} ('{Title}') created by UserId {UserId} and assigned to UserId {AssignedToUserId}",
            createdTask.Id,
            createdTask.Title,
            currentUserId,
            createdTask.AssignedToUserId);

        return CreatedAtAction(nameof(GetTaskById), new { id = createdTask.Id }, MapToResponse(createdTask));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<TaskResponse>> UpdateTask(int id, UpdateTaskRequest req)
    {
        if (req is null)
        {
            return BadRequest(new ProblemDetails { Title = "Bad Request", Detail = "Request body is required.", Status = StatusCodes.Status400BadRequest });
        }

        if (!TryGetCurrentUserId(out var currentUserId))
        {
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = "Invalid user token.", Status = StatusCodes.Status401Unauthorized });
        }

        if (!IsValidEnum(req.Priority) || !IsValidEnum(req.Status))
        {
            return BadRequest(new ProblemDetails { Title = "Bad Request", Detail = "Invalid priority or status.", Status = StatusCodes.Status400BadRequest });
        }

        if (string.IsNullOrWhiteSpace(req.Title) || string.IsNullOrWhiteSpace(req.Category))
        {
            return BadRequest(new ProblemDetails { Title = "Bad Request", Detail = "Title and Category are required.", Status = StatusCodes.Status400BadRequest });
        }

        var task = await _db.Tasks
            .Include(t => t.CreatedByUser)
            .Include(t => t.AssignedToUser)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (task is null)
        {
            return NotFound(new ProblemDetails { Title = "Resource Not Found", Detail = $"Task with ID {id} was not found.", Status = StatusCodes.Status404NotFound });
        }

        if (!IsAdmin() && task.CreatedByUserId != currentUserId && task.AssignedToUserId != currentUserId)
        {
            return Forbid();
        }
        var isDueDateChanged = req.DueDate?.Date != task.DueDate?.Date;
        if (isDueDateChanged && req.DueDate.HasValue && req.DueDate.Value.Date < DateTime.UtcNow.Date)
        {
            return BadRequest(new ProblemDetails { Title = "Bad Request", Detail = "Due date cannot be in the past.", Status = StatusCodes.Status400BadRequest });
        }
        if (req.AssignedToUserId.HasValue && !await _db.Users.AnyAsync(u => u.Id == req.AssignedToUserId.Value))
        {
            return BadRequest(new ProblemDetails { Title = "Bad Request", Detail = $"Assigned user with ID {req.AssignedToUserId.Value} does not exist.", Status = StatusCodes.Status400BadRequest });
        }

        task.Title = req.Title.Trim();
        task.Description = req.Description?.Trim();
        task.Priority = req.Priority;
        task.Status = req.Status;
        task.Category = req.Category.Trim();
        task.DueDate = req.DueDate;
        task.AssignedToUserId = req.AssignedToUserId;
        task.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        await _db.Entry(task).Reference(t => t.AssignedToUser).LoadAsync();
        if (task.CreatedByUser is null)
        {
            await _db.Entry(task).Reference(t => t.CreatedByUser).LoadAsync();
        }

        _logger.LogInformation(
            "Task {TaskId} updated by UserId {UserId} (New Status: {Status}, Priority: {Priority})",
            task.Id,
            currentUserId,
            task.Status,
            task.Priority);

        return Ok(MapToResponse(task));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteTask(int id)
    {
        if (!TryGetCurrentUserId(out var currentUserId))
        {
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = "Invalid user token.", Status = StatusCodes.Status401Unauthorized });
        }

        var task = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == id);
        if (task is null)
        {
            return NotFound(new ProblemDetails { Title = "Resource Not Found", Detail = $"Task with ID {id} was not found.", Status = StatusCodes.Status404NotFound });
        }

        if (!IsAdmin() && task.CreatedByUserId != currentUserId)
        {
            return Forbid();
        }

        _db.Tasks.Remove(task);
        await _db.SaveChangesAsync();

        _logger.LogInformation("Task {TaskId} ('{Title}') deleted by UserId {UserId}", task.Id, task.Title, currentUserId);

        return NoContent();
    }

    [HttpGet("assignees")]
    public async Task<ActionResult<IEnumerable<AssigneeOptionResponse>>> GetAssignees()
    {
        var users = await _db.Users
            .AsNoTracking()
            .OrderBy(u => u.FullName)
            .Select(u => new AssigneeOptionResponse(u.Id, u.FullName, u.Email))
            .ToListAsync();

        return Ok(users);
    }

    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<TaskResponse>> UpdateTaskStatus(int id, UpdateTaskStatusRequest req)
    {
        if (req is null)
        {
            return BadRequest(new ProblemDetails { Title = "Bad Request", Detail = "Request body is required.", Status = StatusCodes.Status400BadRequest });
        }

        if (!TryGetCurrentUserId(out var currentUserId))
        {
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = "Invalid user token.", Status = StatusCodes.Status401Unauthorized });
        }

        if (!IsValidEnum(req.Status))
        {
            return BadRequest(new ProblemDetails { Title = "Bad Request", Detail = "Invalid status.", Status = StatusCodes.Status400BadRequest });
        }

        var task = await _db.Tasks
            .Include(t => t.CreatedByUser)
            .Include(t => t.AssignedToUser)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (task is null)
        {
            return NotFound(new ProblemDetails { Title = "Resource Not Found", Detail = $"Task with ID {id} was not found.", Status = StatusCodes.Status404NotFound });
        }

        if (!IsAdmin() && task.CreatedByUserId != currentUserId && task.AssignedToUserId != currentUserId)
        {
            return Forbid();
        }

        task.Status = req.Status;
        task.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        _logger.LogInformation(
            "Task {TaskId} status updated to {Status} by UserId {UserId}",
            task.Id,
            task.Status,
            currentUserId);

        return Ok(MapToResponse(task));
    }

    private static TaskResponse MapToResponse(TaskItem t) => new(
        t.Id,
        t.Title,
        t.Description,
        t.Priority,
        t.Status,
        t.Category,
        t.DueDate,
        t.CreatedAt,
        t.UpdatedAt,
        t.CreatedByUserId,
        t.CreatedByUser?.FullName ?? "Unknown",
        t.AssignedToUserId,
        t.AssignedToUser?.FullName
    );
}
