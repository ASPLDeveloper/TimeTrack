using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TimeTrack.Web.Contracts;
using TimeTrack.Web.Data;
using TimeTrack.Web.Models;

namespace TimeTrack.Web.Controllers.Api;

[ApiController]
[Route("api/v1/projects")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[IgnoreAntiforgeryToken]
public sealed class ProjectsApiController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public ProjectsApiController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ApiProjectResponse>>> GetProjects([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        if (includeInactive && !User.IsInRole(Roles.Admin) && !User.IsInRole(Roles.HR))
        {
            return Forbid(JwtBearerDefaults.AuthenticationScheme);
        }

        var query = _db.Projects.AsNoTracking();
        if (!includeInactive)
        {
            query = query.Where(project => project.IsActive);
        }

        var projects = await query
            .OrderBy(project => project.Name)
            .Select(project => new ApiProjectResponse(project.Id, project.Name, project.IsActive))
            .ToListAsync(cancellationToken);
        return Ok(projects);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiProjectResponse>> GetProject(int id, CancellationToken cancellationToken)
    {
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (project is null || (!project.IsActive && !User.IsInRole(Roles.Admin) && !User.IsInRole(Roles.HR)))
        {
            return NotFound();
        }

        return Ok(ApiMappings.ToResponse(project));
    }

    [Authorize(Roles = Roles.AdminOrHr)]
    [HttpPost]
    public async Task<ActionResult<ApiProjectResponse>> CreateProject(ApiCreateProjectRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (await _db.Projects.AnyAsync(project => project.Name == name, cancellationToken))
        {
            return Conflict(new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = "Project already exists." });
        }

        var project = new Project { Name = name };
        _db.Projects.Add(project);
        await _db.SaveChangesAsync(cancellationToken);
        var response = ApiMappings.ToResponse(project);
        return CreatedAtAction(nameof(GetProject), new { id = project.Id }, response);
    }

    [Authorize(Roles = Roles.AdminOrHr)]
    [HttpPut("{id:int}/status")]
    public async Task<ActionResult<ApiProjectResponse>> SetProjectStatus(int id, ApiSetActiveRequest request, CancellationToken cancellationToken)
    {
        var project = await _db.Projects.FindAsync(new object[] { id }, cancellationToken);
        if (project is null)
        {
            return NotFound();
        }

        project.IsActive = request.IsActive!.Value;
        await _db.SaveChangesAsync(cancellationToken);
        return Ok(ApiMappings.ToResponse(project));
    }

    [Authorize(Roles = Roles.AdminOrHr)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteProject(int id, CancellationToken cancellationToken)
    {
        var project = await _db.Projects.FindAsync(new object[] { id }, cancellationToken);
        if (project is null)
        {
            return NotFound();
        }

        if (await _db.TimeEntries.AnyAsync(entry => entry.ProjectId == id, cancellationToken))
        {
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "This project is used by timesheet entries. Deactivate it instead."
            });
        }

        _db.Projects.Remove(project);
        await _db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
