using MatchATician.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MatchATician.ViewComponents;

public sealed class BallotCountViewComponent : ViewComponent
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;

    public BallotCountViewComponent(ApplicationDbContext db, UserManager<IdentityUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var userId = _userManager.GetUserId(HttpContext.User);
        if (string.IsNullOrEmpty(userId))
        {
            return Content("0");
        }

        var count = await _db.SlatePicks
            .AsNoTracking()
            .Where(pick => pick.Slate.UserId == userId && !pick.Candidate.IsDeleted)
            .CountAsync();

        return Content(count.ToString());
    }
}
