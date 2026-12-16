using Microsoft.EntityFrameworkCore;
using TimeTrack.Web.Data;
using TimeTrack.Web.Helpers;
using TimeTrack.Web.Models;
using TimeTrack.Web.ViewModels;

namespace TimeTrack.Web.Services;

public sealed class TimesheetService : ITimesheetService
{
    private const decimal MinEntryHours = 0.25m;
    private const decimal MaxDailyHours = 24m;
    private const int MaxRemarksLength = 500;

    private readonly ApplicationDbContext _db;

    public TimesheetService(ApplicationDbContext db)
    {
        _db = db;
    }

    public Task<Timesheet?> FindAsync(string userId, DateOnly weekStart, CancellationToken ct = default) =>
        _db.Timesheets
            .Include(t => t.Entries).ThenInclude(e => e.Project)
            .Include(t => t.ReviewedBy)
            .FirstOrDefaultAsync(t => t.UserId == userId && t.WeekStart == weekStart, ct);

    public Task<Timesheet?> GetByIdAsync(int id, CancellationToken ct = default) =>
        _db.Timesheets
            .Include(t => t.User)
            .Include(t => t.ReviewedBy)
            .Include(t => t.Entries).ThenInclude(e => e.Project)
            .FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task<List<Timesheet>> GetWeekAsync(DateOnly weekStart, CancellationToken ct = default) =>
        _db.Timesheets
            .AsNoTracking()
            .Include(t => t.Entries)
            .Where(t => t.WeekStart == weekStart)
            .ToListAsync(ct);

    public Task<List<Project>> GetActiveProjectsAsync(CancellationToken ct = default) =>
        _db.Projects.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Name).ToListAsync(ct);

    public async Task<OperationResult> AddEntryAsync(string userId, EntryInput input, CancellationToken ct = default)
    {
        var sheet = await GetOrCreateAsync(userId, DateHelper.WeekStart(input.Date), ct);
        if (!IsEditable(sheet.Status))
        {
            return OperationResult.Fail("This timesheet is locked and cannot be edited.");
        }

        if (input.IsWeekOff)
        {
            var weekOffError = ValidateWeekOff(sheet, input);
            if (weekOffError != null)
            {
                return OperationResult.Fail(weekOffError);
            }

            sheet.Entries.Add(new TimeEntry
            {
                Date = input.Date,
                EntryType = EntryType.WeekOff,
                Category = "Week Off",
                TaskName = "Week Off",
                Hours = 0,
                IsAutoApproved = true
            });
            await _db.SaveChangesAsync(ct);
            return OperationResult.Ok("Week Off added and auto-approved.");
        }

        var error = await ValidateWorkEntryAsync(sheet, input, null, ct);
        if (error != null)
        {
            return OperationResult.Fail(error);
        }

        sheet.Entries.Add(new TimeEntry
        {
            Date = input.Date,
            EntryType = EntryType.Work,
            ProjectId = input.ProjectId,
            Category = input.Category!.Trim(),
            TaskName = input.TaskName!.Trim(),
            Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim(),
            Hours = input.Hours!.Value
        });
        await _db.SaveChangesAsync(ct);
        return OperationResult.Ok("Task added.");
    }

    public async Task<OperationResult> UpdateEntryAsync(string userId, EntryInput input, CancellationToken ct = default)
    {
        if (input.Id is null)
        {
            return OperationResult.Fail("Entry not found.");
        }

        var entry = await _db.TimeEntries
            .Include(e => e.Timesheet).ThenInclude(t => t!.Entries)
            .FirstOrDefaultAsync(e => e.Id == input.Id && e.Timesheet!.UserId == userId, ct);

        if (entry is null || entry.Timesheet is null)
        {
            return OperationResult.Fail("Entry not found.");
        }

        if (!IsEditable(entry.Timesheet.Status))
        {
            return OperationResult.Fail("This timesheet is locked and cannot be edited.");
        }

        if (entry.EntryType == EntryType.WeekOff)
        {
            return OperationResult.Fail("Week Off entries cannot be edited. Delete and add again.");
        }

        var error = await ValidateWorkEntryAsync(entry.Timesheet, input, entry.Id, ct);
        if (error != null)
        {
            return OperationResult.Fail(error);
        }

        entry.Date = input.Date;
        entry.ProjectId = input.ProjectId;
        entry.Category = input.Category!.Trim();
        entry.TaskName = input.TaskName!.Trim();
        entry.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        entry.Hours = input.Hours!.Value;
        await _db.SaveChangesAsync(ct);
        return OperationResult.Ok("Task updated.");
    }

    public async Task<OperationResult> DeleteEntryAsync(string userId, int entryId, CancellationToken ct = default)
    {
        var entry = await _db.TimeEntries
            .Include(e => e.Timesheet)
            .FirstOrDefaultAsync(e => e.Id == entryId && e.Timesheet!.UserId == userId, ct);

        if (entry is null || entry.Timesheet is null)
        {
            return OperationResult.Fail("Entry not found.");
        }

        if (!IsEditable(entry.Timesheet.Status))
        {
            return OperationResult.Fail("This timesheet is locked and cannot be edited.");
        }

        _db.TimeEntries.Remove(entry);
        await _db.SaveChangesAsync(ct);
        return OperationResult.Ok("Entry deleted.");
    }

    public async Task<OperationResult> CompleteEntryAsync(string userId, int entryId, CancellationToken ct = default)
    {
        var entry = await _db.TimeEntries
            .Include(timeEntry => timeEntry.Timesheet)
            .FirstOrDefaultAsync(timeEntry => timeEntry.Id == entryId && timeEntry.Timesheet!.UserId == userId, ct);

        if (entry is null || entry.Timesheet is null)
        {
            return OperationResult.Fail("Entry not found.");
        }

        if (entry.EntryType != EntryType.Work)
        {
            return OperationResult.Fail("Only work tasks can be marked complete.");
        }

        if (!IsEditable(entry.Timesheet.Status))
        {
            return OperationResult.Fail("This timesheet is locked and cannot be edited.");
        }

        if (entry.IsCompleted)
        {
            return OperationResult.Fail("This task is already complete.");
        }

        entry.IsCompleted = true;
        await _db.SaveChangesAsync(ct);
        return OperationResult.Ok("Task marked complete.");
    }

    public async Task<OperationResult> SubmitAsync(string userId, DateOnly weekStart, CancellationToken ct = default)
    {
        var sheet = await _db.Timesheets
            .Include(t => t.Entries)
            .FirstOrDefaultAsync(t => t.UserId == userId && t.WeekStart == weekStart, ct);

        if (sheet is null || sheet.Entries.Count == 0)
        {
            return OperationResult.Fail("Add at least one entry before submitting.");
        }

        if (!IsEditable(sheet.Status))
        {
            return OperationResult.Fail("This timesheet has already been submitted.");
        }

        sheet.Status = TimesheetStatus.Submitted;
        sheet.SubmittedAt = DateTime.UtcNow;
        sheet.ReviewedAt = null;
        sheet.ReviewedById = null;
        sheet.ReviewerRemarks = null;

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return OperationResult.Fail("The timesheet was modified by someone else. Please reload and try again.");
        }

        return OperationResult.Ok("Timesheet submitted for approval.");
    }

    public async Task<OperationResult> ReviewAsync(string reviewerId, int timesheetId, bool approve, string? remarks, CancellationToken ct = default)
    {
        var sheet = await _db.Timesheets.FirstOrDefaultAsync(t => t.Id == timesheetId, ct);
        if (sheet is null)
        {
            return OperationResult.Fail("Timesheet not found.");
        }

        if (sheet.Status != TimesheetStatus.Submitted)
        {
            return OperationResult.Fail("Only submitted timesheets can be reviewed.");
        }

        if (sheet.UserId == reviewerId)
        {
            return OperationResult.Fail("You cannot review your own timesheet.");
        }

        var trimmed = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim();
        if (!approve && trimmed is null)
        {
            return OperationResult.Fail("Remarks are required to reject a timesheet.");
        }

        if (trimmed is { Length: > MaxRemarksLength })
        {
            return OperationResult.Fail($"Remarks cannot exceed {MaxRemarksLength} characters.");
        }

        sheet.Status = approve ? TimesheetStatus.Approved : TimesheetStatus.Rejected;
        sheet.ReviewedAt = DateTime.UtcNow;
        sheet.ReviewedById = reviewerId;
        sheet.ReviewerRemarks = trimmed;

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return OperationResult.Fail("The timesheet was modified by someone else. Please reload and try again.");
        }

        return OperationResult.Ok(approve ? "Timesheet approved." : "Timesheet rejected.");
    }

    private async Task<Timesheet> GetOrCreateAsync(string userId, DateOnly weekStart, CancellationToken ct)
    {
        var sheet = await _db.Timesheets
            .Include(t => t.Entries)
            .FirstOrDefaultAsync(t => t.UserId == userId && t.WeekStart == weekStart, ct);

        if (sheet != null)
        {
            return sheet;
        }

        sheet = new Timesheet { UserId = userId, WeekStart = weekStart };
        _db.Timesheets.Add(sheet);

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            _db.Entry(sheet).State = EntityState.Detached;
            sheet = await _db.Timesheets
                .Include(t => t.Entries)
                .FirstAsync(t => t.UserId == userId && t.WeekStart == weekStart, ct);
        }

        return sheet;
    }

    private static bool IsEditable(TimesheetStatus status) =>
        status is TimesheetStatus.Draft or TimesheetStatus.Rejected;

    private static string? ValidateWeekOff(Timesheet sheet, EntryInput input)
    {
        if (!DateHelper.IsWeekend(input.Date))
        {
            return "Week Off can be marked only on Saturday or Sunday.";
        }

        if (sheet.Entries.Any(e => e.Date == input.Date))
        {
            return "This day already has entries. Remove them first.";
        }

        return null;
    }

    private async Task<string?> ValidateWorkEntryAsync(Timesheet sheet, EntryInput input, int? excludeEntryId, CancellationToken ct)
    {
        if (DateHelper.WeekStart(input.Date) != sheet.WeekStart)
        {
            return "Date must fall inside the selected week.";
        }

        if (input.ProjectId is null)
        {
            return "Project is required.";
        }

        if (string.IsNullOrWhiteSpace(input.Category))
        {
            return "Category is required.";
        }

        if (string.IsNullOrWhiteSpace(input.TaskName))
        {
            return "Task name is required.";
        }

        if (input.Hours is null || input.Hours < MinEntryHours || input.Hours > MaxDailyHours)
        {
            return "Hours must be between 0.25 and 24.";
        }

        var projectId = input.ProjectId.Value;
        var projectAvailable = await _db.Projects.AnyAsync(p => p.Id == projectId && p.IsActive, ct);
        if (!projectAvailable)
        {
            return "Selected project is not available.";
        }

        var dayEntries = sheet.Entries
            .Where(e => e.Date == input.Date && e.Id != excludeEntryId)
            .ToList();

        if (dayEntries.Any(e => e.EntryType == EntryType.WeekOff))
        {
            return "This day is marked as Week Off.";
        }

        if (dayEntries.Sum(e => e.Hours) + input.Hours.Value > MaxDailyHours)
        {
            return "Daily total cannot exceed 24 hours.";
        }

        return null;
    }
}
