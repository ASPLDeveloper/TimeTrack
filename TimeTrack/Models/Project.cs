using System.ComponentModel.DataAnnotations;

namespace TimeTrack.Web.Models;

public class Project
{
    public int Id { get; set; }

    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}
