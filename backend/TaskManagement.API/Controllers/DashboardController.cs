using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskManagement.API.Data;
using TaskManagement.API.DTOs;

namespace TaskManagement.API.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize]
public class DashboardController : ControllerBase
{
    private readonly AppDbContext _db;

    public DashboardController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet("stats")]
    public async Task<ActionResult<DashboardStatsResponse>> GetStats()
    {
        var sub = User.FindFirstValue(JwtRegisteredClaimNames.Sub)
                  ?? User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!int.TryParse(sub, out var currentUserId))
        {
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Detail = "Invalid user token.", Status = StatusCodes.Status401Unauthorized });
        }

        var isAdmin = User.IsInRole("Admin");
        var query = _db.Tasks.AsNoTracking().AsQueryable();
        if (!isAdmin)
        {
            query = query.Where(t => t.CreatedByUserId == currentUserId || t.AssignedToUserId == currentUserId);
        }

        var grouped = await query
            .GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();

        var pending = grouped.Where(x => (int)x.Status == 1).Sum(x => x.Count);
        var inProgress = grouped.Where(x => (int)x.Status == 2).Sum(x => x.Count);
        var completed = grouped.Where(x => (int)x.Status == 3).Sum(x => x.Count);
        var total = pending + inProgress + completed;

        return Ok(new DashboardStatsResponse(total, pending, inProgress, completed, isAdmin ? "AllTasks" : "UserTasks"));
    }
}
