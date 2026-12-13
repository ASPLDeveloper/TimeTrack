using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TimeTrack.Web.Contracts;
using TimeTrack.Web.Helpers;
using TimeTrack.Web.Models;
using TimeTrack.Web.Services;
using TimeTrack.Web.ViewModels;

namespace TimeTrack.Web.Controllers.Api;

[ApiController]
[Route("api/v1/timesheets")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = Roles.TimesheetUsers)]
[IgnoreAntiforgeryToken]
public sealed class TimesheetsApiController : ControllerBase
{
    private readonly ITimesheetService _timesheetService;

    public TimesheetsApiController(ITimesheetService timesheetService)
    {
        _timesheetService = timesheetService;
    }

    [HttpGet]
    public async Task<ActionResult<ApiTimesheetResponse>> GetWeek([FromQuery] DateOnly? weekStart, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var normalizedWeekStart = DateHelper.WeekStart(weekStart ?? DateHelper.Today);
        var timesheet = await _timesheetService.FindAsync(userId, normalizedWeekStart, cancellationToken);
        return Ok(ApiMappings.ToResponse(timesheet, userId, normalizedWeekStart));
    }

    [HttpPost("entries")]
    public async Task<IActionResult> AddEntry(ApiTimeEntryRequest request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var date = request.Date!.Value;
        var result = await _timesheetService.AddEntryAsync(userId, ToEntryInput(request, date), cancellationToken);
        if (!result.Succeeded)
        {
            return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = result.Message });
        }

        var weekStart = DateHelper.WeekStart(date);
        var timesheet = await _timesheetService.FindAsync(userId, weekStart, cancellationToken);
        return CreatedAtAction(nameof(GetWeek), new { weekStart }, ApiMappings.ToResponse(timesheet, userId, weekStart));
    }

    [HttpPut("entries/{id:int}")]
    public async Task<IActionResult> UpdateEntry(int id, ApiTimeEntryRequest request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var result = await _timesheetService.UpdateEntryAsync(userId, ToEntryInput(request, request.Date!.Value, id), cancellationToken);
        if (!result.Succeeded)
        {
            return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = result.Message });
        }

        return Ok(new ApiMessageResponse(result.Message));
    }

    [HttpDelete("entries/{id:int}")]
    public async Task<IActionResult> DeleteEntry(int id, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var result = await _timesheetService.DeleteEntryAsync(userId, id, cancellationToken);
        if (!result.Succeeded)
        {
            return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = result.Message });
        }

        return NoContent();
    }

    [HttpPost("submit")]
    public async Task<IActionResult> Submit(ApiSubmitTimesheetRequest request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var weekStart = DateHelper.WeekStart(request.WeekStart!.Value);
        var result = await _timesheetService.SubmitAsync(userId, weekStart, cancellationToken);
        if (!result.Succeeded)
        {
            return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = result.Message });
        }

        return Ok(new ApiMessageResponse(result.Message));
    }

    private static EntryInput ToEntryInput(ApiTimeEntryRequest request, DateOnly date, int? id = null) => new()
    {
        Id = id,
        Date = date,
        IsWeekOff = request.IsWeekOff,
        ProjectId = request.ProjectId,
        Category = request.Category,
        TaskName = request.TaskName,
        Description = request.Description,
        Hours = request.Hours
    };
}
