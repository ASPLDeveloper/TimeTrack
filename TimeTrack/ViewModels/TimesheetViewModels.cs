using Microsoft.AspNetCore.Mvc.Rendering;
using TimeTrack.Web.Helpers;
using TimeTrack.Web.Models;

namespace TimeTrack.Web.ViewModels;

public class DayViewModel
{
    public DateOnly Date { get; set; }
    public decimal Hours { get; set; }
    public bool IsWeekOff { get; set; }
    public bool IsSelected { get; set; }
    public bool IsToday { get; set; }
}

public class TimesheetPageViewModel
{
    public const decimal WeeklyTarget = 40m;

    public DateOnly WeekStart { get; set; }
    public DateOnly WeekEnd => WeekStart.AddDays(6);
    public DateOnly PreviousWeek => WeekStart.AddDays(-7);
    public DateOnly NextWeek => WeekStart.AddDays(7);
    public DateOnly SelectedDay { get; set; }

    public TimesheetStatus Status { get; set; }
    public string? ReviewerRemarks { get; set; }
    public string? ReviewerName { get; set; }

    public List<DayViewModel> Days { get; set; } = new();
    public List<TimeEntry> Entries { get; set; } = new();
    public decimal TotalHours => Entries.Sum(e => e.Hours);
    public decimal ProgressPercent => Math.Min(100m, TotalHours / WeeklyTarget * 100m);

    public EntryInput Input { get; set; } = new();
    public SelectList Projects { get; set; } = new(Array.Empty<Project>(), "Id", "Name");
    public SelectList Categories { get; set; } = new(Array.Empty<string>());

    public bool IsEditable => Status is TimesheetStatus.Draft or TimesheetStatus.Rejected;
    public bool IsEditing => Input.Id.HasValue;
    public bool ShowWeekOff => IsEditable && !IsEditing && DateHelper.IsWeekend(SelectedDay);
    public bool CanSubmit => IsEditable && Entries.Count > 0;
}

public class ApprovalRowViewModel
{
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Designation { get; set; } = string.Empty;
    public int? TimesheetId { get; set; }
    public decimal Hours { get; set; }
    public TimesheetStatus Status { get; set; }
}

public class ApprovalsPageViewModel
{
    public DateOnly WeekStart { get; set; }
    public DateOnly WeekEnd => WeekStart.AddDays(6);
    public DateOnly PreviousWeek => WeekStart.AddDays(-7);
    public DateOnly NextWeek => WeekStart.AddDays(7);
    public List<ApprovalRowViewModel> Rows { get; set; } = new();
    public int PendingCount => Rows.Count(r => r.Status == TimesheetStatus.Submitted);
}

public class ReviewViewModel
{
    public Timesheet Timesheet { get; set; } = null!;
    public bool CanReview { get; set; }
}
