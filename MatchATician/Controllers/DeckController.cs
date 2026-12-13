using Microsoft.AspNetCore.Mvc;

namespace MatchATician.Controllers;

// Serves the Swipe Deck page shell only. All data comes from /api/deck (BitValkyrie8's DeckApiController).
public class DeckController : Controller
{
    // PR 1 (#24/#25): mock defaults to TRUE so you can build against wwwroot/data/deck.mock.json.
    // PR 2 (#27): change the default to false (or delete the parameter) to go live.
    public IActionResult Index(bool mock = true)
    {
        ViewData["Title"] = "Swipe Deck";
        ViewData["Mock"] = mock;
        return View();
    }
}
