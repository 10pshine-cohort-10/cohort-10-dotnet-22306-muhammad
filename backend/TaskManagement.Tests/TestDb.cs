using Microsoft.EntityFrameworkCore;
using TaskManagement.API.Data;

namespace TaskManagement.Tests;

internal static class TestDb
{
    public static AppDbContext Create(string? name = null)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(name ?? Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }
}
