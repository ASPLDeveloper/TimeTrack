using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TimeTrack.Web.Contracts;
using TimeTrack.Web.Helpers;
using TimeTrack.Web.Models;
using TimeTrack.Web.Services;

namespace TimeTrack.Web.Controllers.Api;

[ApiController]
[Route("api/v1/approvals")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = $"{Roles.Manager},{Roles.Admin}")]
[IgnoreAntiforgeryToken]
public sealed class ApprovalsApiController : ControllerBase
{
    private readonly ITimesheetService _timesheetService;
    private readonly UserManager<ApplicationUser> _userManager;

    public ApprovalsApiController(ITimesheetService timesheetService, UserManager<ApplicationUser> userManager)
    {
        _timesheetService = timesheetService;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ApiApprovalRowResponse>>> GetWeek([FromQuery] DateOnly? weekStart, CancellationToken cancellationToken)
    {
        var normalizedWeekStart = DateHelper.WeekStart(weekStart ?? DateHelper.Today);
        var timeEntryUsers = new List<ApplicationUser>();
        foreach (var role in Roles.TimesheetUserRoles)
        {
            timeEntryUsers.AddRange(await _userManager.GetUsersInRoleAsync(role));
        }

        var timesheets = (await _timesheetService.GetWeekAsync(normalizedWeekStart, cancellationToken))
            .ToDictionary(timesheet => timesheet.UserId);

        var response = timeEntryUsers
            .DistinctBy(user => user.Id)
            .Where(employee => employee.IsActive)
            .OrderBy(employee => employee.FullName)
            .Select(employee =>
            {
                timesheets.TryGetValue(employee.Id, out var timesheet);
                return new ApiApprovalRowResponse(
                    employee.Id,
                    employee.FullName,
                    employee.Designation,
                    timesheet?.Id,
                    timesheet?.TotalHours ?? 0m,
                    timesheet?.Status.ToString() ?? TimesheetStatus.Draft.ToString());
            })
            .ToList();

        return Ok(response);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiTimesheetResponse>> GetDetails(int id, CancellationToken cancellationToken)
    {
        var timesheet = await _timesheetService.GetByIdAsync(id, cancellationToken);
        if (timesheet is null)
        {
            return NotFound();
        }

        return Ok(ApiMappings.ToResponse(timesheet, timesheet.UserId, timesheet.WeekStart));
    }

    [HttpPost("{id:int}/review")]
    public async Task<IActionResult> Review(int id, ApiReviewRequest request, CancellationToken cancellationToken)
    {
        var reviewerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(reviewerId))
        {
            return Unauthorized();
        }

        var result = await _timesheetService.ReviewAsync(reviewerId, id, request.Approve!.Value, request.Remarks, cancellationToken);
        if (!result.Succeeded)
        {
            var statusCode = result.Message == "Timesheet not found."
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;
            return Problem(statusCode: statusCode, title: result.Message);
        }

        return Ok(new ApiMessageResponse(result.Message));
    }
}
