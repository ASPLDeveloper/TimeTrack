using Microsoft.AspNetCore.Mvc;
using TimeTrack.Web.Services;

namespace TimeTrack.Web.Controllers;

public abstract class AppController : Controller
{
    protected void Flash(OperationResult result) =>
        TempData[result.Succeeded ? "Success" : "Error"] = result.Message;

    protected string? FirstModelError() =>
        ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault(m => !string.IsNullOrEmpty(m));
}
