using System.ComponentModel.DataAnnotations;

namespace TimeTrack.Web.ViewModels;

public class EntryInput
{
    public int? Id { get; set; }

    [Required]
    public DateOnly Date { get; set; }

    public bool IsWeekOff { get; set; }

    public int? ProjectId { get; set; }

    [StringLength(50)]
    public string? Category { get; set; }

    [StringLength(150)]
    public string? TaskName { get; set; }

    [StringLength(500)]
    public string? Description { get; set; }

    public decimal? Hours { get; set; }
}
