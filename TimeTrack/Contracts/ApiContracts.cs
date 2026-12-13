using System.ComponentModel.DataAnnotations;

namespace TimeTrack.Web.Contracts;

public sealed class ApiTokenRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}

public sealed record ApiTokenResponse(string AccessToken, string TokenType, DateTime ExpiresAtUtc, ApiUserResponse User);

public sealed record ApiUserResponse(
    string Id,
    string Email,
    string FullName,
    string Designation,
    bool IsActive,
    IReadOnlyList<string> Roles);

public sealed class ApiCreateUserRequest
{
    [Required, StringLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string Designation { get; set; } = string.Empty;

    [Required]
    public string Role { get; set; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 12)]
    public string Password { get; set; } = string.Empty;
}

public sealed class ApiSetActiveRequest
{
    [Required]
    public bool? IsActive { get; set; }
}

public sealed class ApiCreateProjectRequest
{
    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;
}

public sealed class ApiTimeEntryRequest
{
    [Required]
    public DateOnly? Date { get; set; }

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

public sealed class ApiSubmitTimesheetRequest
{
    [Required]
    public DateOnly? WeekStart { get; set; }
}

public sealed class ApiReviewRequest
{
    [Required]
    public bool? Approve { get; set; }

    [StringLength(500)]
    public string? Remarks { get; set; }
}

public sealed record ApiProjectResponse(int Id, string Name, bool IsActive);

public sealed record ApiTimeEntryResponse(
    int Id,
    DateOnly Date,
    string EntryType,
    int? ProjectId,
    string? ProjectName,
    string Category,
    string TaskName,
    string? Description,
    decimal Hours,
    bool IsAutoApproved);

public sealed record ApiTimesheetResponse(
    int? Id,
    string UserId,
    string? UserName,
    DateOnly WeekStart,
    DateOnly WeekEnd,
    string Status,
    decimal TotalHours,
    string? ReviewerRemarks,
    string? ReviewedByName,
    IReadOnlyList<ApiTimeEntryResponse> Entries);

public sealed record ApiApprovalRowResponse(
    string UserId,
    string FullName,
    string Designation,
    int? TimesheetId,
    decimal Hours,
    string Status);

public sealed record ApiMessageResponse(string Message);
