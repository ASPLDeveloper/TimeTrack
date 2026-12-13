using System.ComponentModel.DataAnnotations;

namespace TimeTrack.Web.Models;

public class Timesheet
{
    public int Id { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser? User { get; set; }

    public DateOnly WeekStart { get; set; }

    public TimesheetStatus Status { get; set; } = TimesheetStatus.Draft;

    public DateTime? SubmittedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }

    public string? ReviewedById { get; set; }
    public ApplicationUser? ReviewedBy { get; set; }

    [StringLength(500)]
    public string? ReviewerRemarks { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public ICollection<TimeEntry> Entries { get; set; } = new List<TimeEntry>();

    public decimal TotalHours => Entries.Sum(e => e.Hours);
}
