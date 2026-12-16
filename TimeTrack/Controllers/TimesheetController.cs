using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using TimeTrack.Web.Helpers;
using TimeTrack.Web.Models;
using TimeTrack.Web.Services;
using TimeTrack.Web.ViewModels;

namespace TimeTrack.Web.Controllers;

[Authorize(Roles = Roles.TimesheetUsers)]
public class TimesheetController : AppController
{
    private static readonly string[] Categories =
    {
        "Development", "Testing", "Code Review", "Deployment", "Meeting", "Documentation", "Support", "R&D"
    };

    private readonly ITimesheetService _service;
    private readonly UserManager<ApplicationUser> _userManager;

    public TimesheetController(ITimesheetService service, UserManager<ApplicationUser> userManager)
    {
        _service = service;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? week, DateOnly? day, int? editId, CancellationToken ct)
    {
        var userId = _userManager.GetUserId(User)!;
        var today = DateHelper.Today;
        var weekStart = DateHelper.WeekStart(week ?? today);
        var sheet = await _service.FindAsync(userId, weekStart, ct);

        var entries = sheet?.Entries.OrderBy(e => e.Date).ThenBy(e => e.Id).ToList() ?? new List<TimeEntry>();
        var status = sheet?.Status ?? TimesheetStatus.Draft;
        var editable = status is TimesheetStatus.Draft or TimesheetStatus.Rejected;

        var selected = day ?? (DateHelper.WeekStart(today) == weekStart ? today : weekStart);
        if (selected < weekStart || selected > weekStart.AddDays(6))
        {
            selected = weekStart;
        }

        var input = new EntryInput { Date = selected };
        var editEntry = editable && editId.HasValue
            ? entries.FirstOrDefault(e => e.Id == editId.Value && e.EntryType == EntryType.Work)
            : null;

        if (editEntry != null)
        {
            selected = editEntry.Date;
            input = new EntryInput
            {
                Id = editEntry.Id,
                Date = editEntry.Date,
                ProjectId = editEntry.ProjectId,
                Category = editEntry.Category,
                TaskName = editEntry.TaskName,
                Description = editEntry.Description,
                Hours = editEntry.Hours
            };
        }

        var projects = await _service.GetActiveProjectsAsync(ct);

        var model = new TimesheetPageViewModel
        {
            WeekStart = weekStart,
            SelectedDay = selected,
            Status = status,
            ReviewerRemarks = sheet?.ReviewerRemarks,
            ReviewerName = sheet?.ReviewedBy?.FullName,
            Entries = entries,
            Input = input,
            Projects = new SelectList(projects, nameof(Project.Id), nameof(Project.Name), input.ProjectId),
            Categories = new SelectList(Categories, input.Category),
            Days = Enumerable.Range(0, 7).Select(i =>
            {
                var date = weekStart.AddDays(i);
                var dayEntries = entries.Where(e => e.Date == date).ToList();
                return new DayViewModel
                {
                    Date = date,
                    Hours = dayEntries.Sum(e => e.Hours),
                    IsWeekOff = dayEntries.Any(e => e.EntryType == EntryType.WeekOff),
                    IsSelected = date == selected,
                    IsToday = date == today
                };
            }).ToList()
        };

        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> AddEntry([Bind(Prefix = "Input")] EntryInput input, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = FirstModelError() ?? "Invalid input.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _service.AddEntryAsync(_userManager.GetUserId(User)!, input, ct);
        Flash(result);
        return RedirectToDay(input.Date);
    }

    [HttpPost]
    public async Task<IActionResult> UpdateEntry([Bind(Prefix = "Input")] EntryInput input, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = FirstModelError() ?? "Invalid input.";
            return RedirectToDay(input.Date);
        }

        var result = await _service.UpdateEntryAsync(_userManager.GetUserId(User)!, input, ct);
        Flash(result);
        return RedirectToDay(input.Date);
    }

    [HttpPost]
    public async Task<IActionResult> DeleteEntry(int id, DateOnly weekStart, CancellationToken ct)
    {
        var result = await _service.DeleteEntryAsync(_userManager.GetUserId(User)!, id, ct);
        Flash(result);
        return RedirectToAction(nameof(Index), new { week = weekStart.Iso() });
    }

    [HttpPost]
    public async Task<IActionResult> CompleteEntry(int id, DateOnly weekStart, CancellationToken ct)
    {
        var result = await _service.CompleteEntryAsync(_userManager.GetUserId(User)!, id, ct);
        Flash(result);
        return RedirectToAction(nameof(Index), new { week = weekStart.Iso() });
    }

    [HttpPost]
    public async Task<IActionResult> Submit(DateOnly weekStart, CancellationToken ct)
    {
        var result = await _service.SubmitAsync(_userManager.GetUserId(User)!, weekStart, ct);
        Flash(result);
        return RedirectToAction(nameof(Index), new { week = weekStart.Iso() });
    }

    private IActionResult RedirectToDay(DateOnly date) =>
        RedirectToAction(nameof(Index), new { week = DateHelper.WeekStart(date).Iso(), day = date.Iso() });
}
