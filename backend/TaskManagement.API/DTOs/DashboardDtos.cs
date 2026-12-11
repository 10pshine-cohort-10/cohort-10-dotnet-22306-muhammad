namespace TaskManagement.API.DTOs;

public record DashboardStatsResponse(
    int Total,
    int Pending,
    int InProgress,
    int Completed,
    string Scope
);
