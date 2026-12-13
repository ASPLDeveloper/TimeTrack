using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TimeTrack.Web.Models;

namespace TimeTrack.Web.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        if (User.IsInRole(Roles.Manager) || User.IsInRole(Roles.Admin))
        {
            return RedirectToAction("Index", "Approvals");
        }

        if (Roles.TimesheetUserRoles.Any(User.IsInRole))
        {
            return RedirectToAction("Index", "Timesheet");
        }

        return RedirectToAction("AccessDenied", "Account");
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(Activity.Current?.Id ?? HttpContext.TraceIdentifier);
}
