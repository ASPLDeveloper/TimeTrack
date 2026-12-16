using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TimeTrack.Web.Contracts;
using TimeTrack.Web.Data;
using TimeTrack.Web.Models;

namespace TimeTrack.Web.Controllers.Api;

[ApiController]
[Route("api/v1/users")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = Roles.AdminOrHr)]
[IgnoreAntiforgeryToken]
public sealed class UsersApiController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;

    public UsersApiController(UserManager<ApplicationUser> userManager, ApplicationDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ApiUserResponse>>> GetUsers(CancellationToken cancellationToken)
    {
        var users = await _userManager.Users
            .AsNoTracking()
            .OrderBy(user => user.FullName)
            .ToListAsync(cancellationToken);
        var response = new List<ApiUserResponse>(users.Count);
        foreach (var user in users)
        {
            response.Add(await ToResponseAsync(user));
        }

        return Ok(response);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ApiUserResponse>> GetUser(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        return Ok(await ToResponseAsync(user));
    }

    [HttpPost]
    public async Task<ActionResult<ApiUserResponse>> CreateUser(ApiCreateUserRequest request)
    {
        if (!Roles.All.Contains(request.Role))
        {
            return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = "Select a valid role." });
        }

        var user = new ApplicationUser
        {
            UserName = request.Email.Trim(),
            Email = request.Email.Trim(),
            EmailConfirmed = true,
            FullName = request.FullName.Trim(),
            Designation = request.Designation.Trim(),
            IsActive = true
        };

        var createResult = await _userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = string.Join(" ", createResult.Errors.Select(error => error.Description))
            });
        }

        var roleResult = await _userManager.AddToRoleAsync(user, request.Role);
        if (!roleResult.Succeeded)
        {
            var cleanupResult = await _userManager.DeleteAsync(user);
            var errors = string.Join(" ", roleResult.Errors.Select(error => error.Description));
            if (!cleanupResult.Succeeded)
            {
                errors += " Cleanup failed: " + string.Join(" ", cleanupResult.Errors.Select(error => error.Description));
                return Problem(statusCode: StatusCodes.Status500InternalServerError, title: errors);
            }

            return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = errors });
        }

        var response = await ToResponseAsync(user);
        return CreatedAtAction(nameof(GetUser), new { id = user.Id }, response);
    }

    [HttpPut("{id}/status")]
    public async Task<ActionResult<ApiUserResponse>> SetUserStatus(string id, ApiSetActiveRequest request)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        if (user.Id == _userManager.GetUserId(User) && !request.IsActive!.Value)
        {
            return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = "You cannot deactivate your own account." });
        }

        user.IsActive = request.IsActive!.Value;
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = string.Join(" ", result.Errors.Select(error => error.Description))
            });
        }

        return Ok(await ToResponseAsync(user));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteUser(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        if (user.Id == _userManager.GetUserId(User))
        {
            return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = "You cannot delete your own account." });
        }

        var hasTimesheetHistory = await _db.Timesheets
            .AnyAsync(timesheet => timesheet.UserId == id || timesheet.ReviewedById == id);
        if (hasTimesheetHistory)
        {
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "This user has timesheet history. Deactivate the account instead."
            });
        }

        var result = await _userManager.DeleteAsync(user);
        if (!result.Succeeded)
        {
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = string.Join(" ", result.Errors.Select(error => error.Description))
            });
        }

        return NoContent();
    }

    private async Task<ApiUserResponse> ToResponseAsync(ApplicationUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);
        return new ApiUserResponse(
            user.Id,
            user.Email ?? string.Empty,
            user.FullName,
            user.Designation,
            user.IsActive,
            roles.ToArray());
    }
}
