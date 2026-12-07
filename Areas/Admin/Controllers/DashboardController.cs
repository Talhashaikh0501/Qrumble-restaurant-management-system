using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RestaurantQR.Data;
using RestaurantQR.Models;

namespace RestaurantQR.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "RestaurantAdmin")]
    public class DashboardController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _context;

        public DashboardController(
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext context)
        {
            _userManager = userManager;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null || user.RestaurantId == null)
            {
                return Forbid();
            }

            var restaurant = await _context.Restaurants
                .FirstOrDefaultAsync(r => r.Id == user.RestaurantId);

            if (restaurant == null)
            {
                return NotFound();
            }

            return View(restaurant);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleMenuOnlyMode()
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null || user.RestaurantId == null)
            {
                return Forbid();
            }

            var restaurant = await _context.Restaurants
                .FirstOrDefaultAsync(r => r.Id == user.RestaurantId);

            if (restaurant == null)
            {
                return NotFound();
            }

            restaurant.MenuOnlyMode = !restaurant.MenuOnlyMode;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }
        
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveGoogleReviewSettings(bool googleReviewEnabled, string? googleReviewUrl)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null || user.RestaurantId == null)
            {
                return Forbid();
            }

            var restaurant = await _context.Restaurants
                .FirstOrDefaultAsync(r => r.Id == user.RestaurantId.Value);

            if (restaurant == null)
            {
                return NotFound();
            }

            var reviewUrl = googleReviewUrl?.Trim();

            if (googleReviewEnabled)
            {
                if (string.IsNullOrWhiteSpace(reviewUrl) ||
                    !Uri.TryCreate(reviewUrl, UriKind.Absolute, out var parsedUrl) ||
                    (parsedUrl.Scheme != Uri.UriSchemeHttp && parsedUrl.Scheme != Uri.UriSchemeHttps))
                {
                    TempData["GoogleReviewError"] = "Enter a valid Google review link before enabling review invitations.";
                    return RedirectToAction(nameof(Index));
                }
            }

            restaurant.GoogleReviewEnabled = googleReviewEnabled;
            restaurant.GoogleReviewUrl = string.IsNullOrWhiteSpace(reviewUrl) ? null : reviewUrl;

            await _context.SaveChangesAsync();

            TempData["GoogleReviewSuccess"] = googleReviewEnabled
                ? "Google review invitations are now enabled."
                : "Google review invitations are now disabled.";

            return RedirectToAction(nameof(Index));
        }
    }
}
