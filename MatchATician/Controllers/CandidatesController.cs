using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MatchATician.Controllers;

[AllowAnonymous]
public class CandidatesController : Controller
{
    [HttpGet]
    public IActionResult Directory()
    {
        ViewData["Title"] = "Candidate directory";
        return View();
    }
}
