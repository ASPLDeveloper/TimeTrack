using System.ComponentModel.DataAnnotations;

namespace TimeTrack.Web.Models;

public class TimeEntry
{
    public int Id { get; set; }

    public int TimesheetId { get; set; }
    public Timesheet? Timesheet { get; set; }

    public DateOnly Date { get; set; }

    public int? ProjectId { get; set; }
    public Project? Project { get; set; }

    [Required, StringLength(50)]
    public string Category { get; set; } = string.Empty;

    [Required, StringLength(150)]
    public string TaskName { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    public decimal Hours { get; set; }

    public EntryType EntryType { get; set; } = EntryType.Work;

    public bool IsAutoApproved { get; set; }

    public bool IsCompleted { get; set; }
}
