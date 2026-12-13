using TimeTrack.Web.Models;

namespace TimeTrack.Web.Helpers;

public static class StatusExtensions
{
    public static string BadgeClass(this TimesheetStatus status) => status switch
    {
        TimesheetStatus.Submitted => "text-bg-warning",
        TimesheetStatus.Approved => "text-bg-success",
        TimesheetStatus.Rejected => "text-bg-danger",
        _ => "text-bg-secondary"
    };
}
