using TimeTrack.Web.Models;

namespace TimeTrack.Web.Contracts;

public static class ApiMappings
{
    public static ApiProjectResponse ToResponse(Project project) =>
        new(project.Id, project.Name, project.IsActive);

    public static ApiTimesheetResponse ToResponse(Timesheet? timesheet, string userId, DateOnly weekStart, string? userName = null)
    {
        var entries = timesheet?.Entries
            .OrderBy(entry => entry.Date)
            .ThenBy(entry => entry.Id)
            .Select(entry => new ApiTimeEntryResponse(
                entry.Id,
                entry.Date,
                entry.EntryType.ToString(),
                entry.ProjectId,
                entry.Project?.Name,
                entry.Category,
                entry.TaskName,
                entry.Description,
                entry.Hours,
                entry.IsAutoApproved))
            .ToList() ?? new List<ApiTimeEntryResponse>();

        return new ApiTimesheetResponse(
            timesheet?.Id,
            userId,
            userName ?? timesheet?.User?.FullName,
            weekStart,
            weekStart.AddDays(6),
            timesheet?.Status.ToString() ?? TimesheetStatus.Draft.ToString(),
            timesheet?.TotalHours ?? 0m,
            timesheet?.ReviewerRemarks,
            timesheet?.ReviewedBy?.FullName,
            entries);
    }
}
