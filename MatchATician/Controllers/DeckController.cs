using Microsoft.AspNetCore.Mvc;

namespace MatchATician.Controllers;

// Serves the Swipe Deck page shell only. All data comes from /api/deck (BitValkyrie8's DeckApiController).
public class DeckController : Controller
{
    // Guest users can browse live candidates; save actions require authentication.
    public IActionResult Index(bool mock = false)
    {
        ViewData["Title"] = "Swipe Deck";
        ViewData["Mock"] = mock;
        return View();
    }
}
