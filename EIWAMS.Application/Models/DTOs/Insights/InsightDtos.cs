namespace EIWAMS.Application.Models.DTOs.Insights;

/// <summary>
/// Role-driven home dashboard. Deserialised from the JSON document returned by usp_Dashboard_Home; sections that belong to
/// later modules are ignored. Queue sections are null when the user does not hold the corresponding permission.
/// </summary>
public sealed class HomeDashboardDto
{
    public MyRequestsSummary MyRequests { get; set; } = new();
    public QueueSummaryDto? PendingManager { get; set; }
    public QueueSummaryDto? PendingHr { get; set; }
    public QueueSummaryDto? PendingSecurity { get; set; }
    public QueueSummaryDto? PendingIdCard { get; set; }
}

public sealed class MyRequestsSummary
{
    public int Open { get; set; }
    public int Closed { get; set; }
    public IReadOnlyList<HomeWorkItemDto> Recent { get; set; } = [];
}

public sealed class QueueSummaryDto
{
    public int Count { get; set; }
    public string Route { get; set; } = string.Empty;
    public IReadOnlyList<HomeWorkItemDto> Top { get; set; } = [];
}

public sealed class HomeWorkItemDto
{
    public string RequestKind { get; set; } = string.Empty;
    public long RequestId { get; set; }
    public string RequestNumber { get; set; } = string.Empty;
    public string RequestType { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string EmployeeNumber { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? CurrentStage { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public string Route { get; set; } = string.Empty;
}
