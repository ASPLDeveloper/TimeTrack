using TimeTrack.Web.Models;
using TimeTrack.Web.ViewModels;

namespace TimeTrack.Web.Services;

public interface ITimesheetService
{
    Task<Timesheet?> FindAsync(string userId, DateOnly weekStart, CancellationToken ct = default);
    Task<Timesheet?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<List<Timesheet>> GetWeekAsync(DateOnly weekStart, CancellationToken ct = default);
    Task<List<Project>> GetActiveProjectsAsync(CancellationToken ct = default);
    Task<OperationResult> AddEntryAsync(string userId, EntryInput input, CancellationToken ct = default);
    Task<OperationResult> UpdateEntryAsync(string userId, EntryInput input, CancellationToken ct = default);
    Task<OperationResult> DeleteEntryAsync(string userId, int entryId, CancellationToken ct = default);
    Task<OperationResult> CompleteEntryAsync(string userId, int entryId, CancellationToken ct = default);
    Task<OperationResult> SubmitAsync(string userId, DateOnly weekStart, CancellationToken ct = default);
    Task<OperationResult> ReviewAsync(string reviewerId, int timesheetId, bool approve, string? remarks, CancellationToken ct = default);
}
