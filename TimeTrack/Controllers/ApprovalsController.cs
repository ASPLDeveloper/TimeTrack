using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TimeTrack.Web.Helpers;
using TimeTrack.Web.Models;
using TimeTrack.Web.Services;
using TimeTrack.Web.ViewModels;

namespace TimeTrack.Web.Controllers;

[Authorize(Roles = $"{Roles.Manager},{Roles.Admin}")]
public class ApprovalsController : AppController
{
    private readonly ITimesheetService _service;
    private readonly UserManager<ApplicationUser> _userManager;

    public ApprovalsController(ITimesheetService service, UserManager<ApplicationUser> userManager)
    {
        _service = service;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? week, CancellationToken ct)
    {
        var weekStart = DateHelper.WeekStart(week ?? DateHelper.Today);
        var timeEntryUsers = new List<ApplicationUser>();
        foreach (var role in Roles.TimesheetUserRoles)
        {
            timeEntryUsers.AddRange(await _userManager.GetUsersInRoleAsync(role));
        }

        var sheets = (await _service.GetWeekAsync(weekStart, ct)).ToDictionary(s => s.UserId);

        var rows = timeEntryUsers
            .DistinctBy(user => user.Id)
            .Where(u => u.IsActive)
            .OrderBy(u => u.FullName)
            .Select(u =>
            {
                sheets.TryGetValue(u.Id, out var sheet);
                return new ApprovalRowViewModel
                {
                    UserId = u.Id,
                    FullName = u.FullName,
                    Designation = u.Designation,
                    TimesheetId = sheet?.Id,
                    Hours = sheet?.TotalHours ?? 0,
                    Status = sheet?.Status ?? TimesheetStatus.Draft
                };
            })
            .ToList();

        return View(new ApprovalsPageViewModel { WeekStart = weekStart, Rows = rows });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var sheet = await _service.GetByIdAsync(id, ct);
        if (sheet is null)
        {
            return NotFound();
        }

        return View(new ReviewViewModel
        {
            Timesheet = sheet,
            CanReview = sheet.Status == TimesheetStatus.Submitted && sheet.UserId != _userManager.GetUserId(User)
        });
    }

    [HttpPost]
    public async Task<IActionResult> Review(int id, bool approve, string? remarks, CancellationToken ct)
    {
        var result = await _service.ReviewAsync(_userManager.GetUserId(User)!, id, approve, remarks, ct);
        Flash(result);
        return RedirectToAction(nameof(Details), new { id });
    }
}
