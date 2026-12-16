using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TimeTrack.Web.Data;
using TimeTrack.Web.Models;
using TimeTrack.Web.Services;
using TimeTrack.Web.ViewModels;

namespace TimeTrack.Web.Controllers;

[Authorize(Roles = Roles.Admin)]
public class AdminController : AppController
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;

    public AdminController(UserManager<ApplicationUser> userManager, ApplicationDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Users() => View(await BuildUsersPageAsync(new CreateUserInput { Role = Roles.AssociateTechnicalConsultant }));

    [HttpGet]
    public Task<IActionResult> ResetPassword(string id) => PasswordPageAsync(id, nameof(ResetPassword));

    [HttpPost]
    public Task<IActionResult> ResetPassword(AdminPasswordViewModel input) => UpdatePasswordAsync(input, nameof(ResetPassword));

    [HttpGet]
    public Task<IActionResult> ChangePassword(string id) => PasswordPageAsync(id, nameof(ChangePassword));

    [HttpPost]
    public Task<IActionResult> ChangePassword(AdminPasswordViewModel input) => UpdatePasswordAsync(input, nameof(ChangePassword));

    [HttpPost]
    public async Task<IActionResult> CreateUser([Bind(Prefix = "Input")] CreateUserInput input)
    {
        if (!Roles.All.Contains(input.Role))
        {
            ModelState.AddModelError("Input.Role", "Select a valid role.");
        }

        if (ModelState.IsValid)
        {
            var user = new ApplicationUser
            {
                UserName = input.Email.Trim(),
                Email = input.Email.Trim(),
                EmailConfirmed = true,
                FullName = input.FullName.Trim(),
                Designation = input.Designation.Trim(),
                IsActive = true
            };

            var created = await _userManager.CreateAsync(user, input.Password);
            if (created.Succeeded)
            {
                var assignedRole = await _userManager.AddToRoleAsync(user, input.Role);
                if (!assignedRole.Succeeded)
                {
                    var rollback = await _userManager.DeleteAsync(user);
                    var errors = string.Join(" ", assignedRole.Errors.Select(error => error.Description));
                    if (!rollback.Succeeded)
                    {
                        errors = $"{errors} The unassigned user could not be removed: {string.Join(" ", rollback.Errors.Select(error => error.Description))}";
                    }

                    Flash(OperationResult.Fail($"User could not be assigned to role '{input.Role}'. {errors}"));
                    return RedirectToAction(nameof(Users));
                }

                Flash(OperationResult.Ok("User created."));
                return RedirectToAction(nameof(Users));
            }

            foreach (var error in created.Errors)
            {
                ModelState.AddModelError("Input.Password", error.Description);
            }
        }

        return View(nameof(Users), await BuildUsersPageAsync(input));
    }

    [HttpPost]
    public async Task<IActionResult> ToggleUser(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            Flash(OperationResult.Fail("User not found."));
            return RedirectToAction(nameof(Users));
        }

        if (user.Id == _userManager.GetUserId(User))
        {
            Flash(OperationResult.Fail("You cannot deactivate your own account."));
            return RedirectToAction(nameof(Users));
        }

        user.IsActive = !user.IsActive;
        await _userManager.UpdateAsync(user);
        Flash(OperationResult.Ok(user.IsActive ? "User activated." : "User deactivated."));
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteUser(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            Flash(OperationResult.Fail("User not found."));
            return RedirectToAction(nameof(Users));
        }

        if (user.Id == _userManager.GetUserId(User))
        {
            Flash(OperationResult.Fail("You cannot delete your own account."));
            return RedirectToAction(nameof(Users));
        }

        var hasTimesheetHistory = await _db.Timesheets
            .AnyAsync(timesheet => timesheet.UserId == id || timesheet.ReviewedById == id);
        if (hasTimesheetHistory)
        {
            Flash(OperationResult.Fail("This user has timesheet history and cannot be deleted. Deactivate the account instead."));
            return RedirectToAction(nameof(Users));
        }

        var result = await _userManager.DeleteAsync(user);
        if (!result.Succeeded)
        {
            var errors = string.Join(" ", result.Errors.Select(error => error.Description));
            Flash(OperationResult.Fail($"User could not be deleted: {errors}"));
            return RedirectToAction(nameof(Users));
        }

        Flash(OperationResult.Ok("User deleted."));
        return RedirectToAction(nameof(Users));
    }

    [HttpGet]
    public async Task<IActionResult> Projects() =>
        View(await _db.Projects.AsNoTracking().OrderBy(p => p.Name).ToListAsync());

    [HttpPost]
    public async Task<IActionResult> AddProject(string? name)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > 150)
        {
            Flash(OperationResult.Fail("Project name is required and must be under 150 characters."));
            return RedirectToAction(nameof(Projects));
        }

        if (await _db.Projects.AnyAsync(p => p.Name == trimmed))
        {
            Flash(OperationResult.Fail("Project already exists."));
            return RedirectToAction(nameof(Projects));
        }

        _db.Projects.Add(new Project { Name = trimmed });
        await _db.SaveChangesAsync();
        Flash(OperationResult.Ok("Project added."));
        return RedirectToAction(nameof(Projects));
    }

    [HttpPost]
    public async Task<IActionResult> ToggleProject(int id)
    {
        var project = await _db.Projects.FindAsync(id);
        if (project is null)
        {
            Flash(OperationResult.Fail("Project not found."));
            return RedirectToAction(nameof(Projects));
        }

        project.IsActive = !project.IsActive;
        await _db.SaveChangesAsync();
        Flash(OperationResult.Ok(project.IsActive ? "Project activated." : "Project deactivated."));
        return RedirectToAction(nameof(Projects));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteProject(int id)
    {
        var project = await _db.Projects.FindAsync(id);
        if (project is null)
        {
            Flash(OperationResult.Fail("Project not found."));
            return RedirectToAction(nameof(Projects));
        }

        if (await _db.TimeEntries.AnyAsync(entry => entry.ProjectId == id))
        {
            Flash(OperationResult.Fail("This project is used by timesheet entries and cannot be deleted. Deactivate it instead."));
            return RedirectToAction(nameof(Projects));
        }

        _db.Projects.Remove(project);
        await _db.SaveChangesAsync();
        Flash(OperationResult.Ok("Project deleted."));
        return RedirectToAction(nameof(Projects));
    }

    private async Task<IActionResult> PasswordPageAsync(string id, string actionName)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        return View("Password", new AdminPasswordViewModel
        {
            UserId = user.Id,
            UserEmail = user.Email ?? string.Empty,
            ActionName = actionName
        });
    }

    private async Task<IActionResult> UpdatePasswordAsync(AdminPasswordViewModel input, string actionName)
    {
        var user = await _userManager.FindByIdAsync(input.UserId);
        if (user is null)
        {
            return NotFound();
        }

        input.ActionName = actionName;
        input.UserEmail = user.Email ?? string.Empty;
        if (!ModelState.IsValid)
        {
            return View("Password", input);
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, token, input.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View("Password", input);
        }

        Flash(OperationResult.Ok($"Password updated for {user.Email}."));
        return RedirectToAction(nameof(Users));
    }

    private async Task<UsersPageViewModel> BuildUsersPageAsync(CreateUserInput input)
    {
        var users = await _userManager.Users.OrderBy(u => u.FullName).ToListAsync();
        var rows = new List<UserRowViewModel>();

        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);
            rows.Add(new UserRowViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                Designation = user.Designation,
                Role = string.Join(", ", roles),
                IsActive = user.IsActive
            });
        }

        return new UsersPageViewModel { Users = rows, Input = input };
    }
}
