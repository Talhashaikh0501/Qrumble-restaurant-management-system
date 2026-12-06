using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RestaurantQR.Models;
using RestaurantQR.ViewModels;

namespace RestaurantQR.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "RestaurantAdmin")]
    public class StaffController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;

        public StaffController(
            UserManager<ApplicationUser> userManager)
        {
            _userManager = userManager;
        }

        private async Task<ApplicationUser?> GetCurrentUserAsync()
        {
            return await _userManager.GetUserAsync(User);
        }

        // -----------------------------------------------
        // KITCHEN USERS
        // -----------------------------------------------

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var admin = await GetCurrentUserAsync();

            if (admin?.RestaurantId == null)
            {
                return Forbid();
            }

            var restaurantUsers = await _userManager.Users
                .Where(u =>
                    u.RestaurantId == admin.RestaurantId)
                .ToListAsync();

            var kitchenUsers =
                new List<ApplicationUser>();

            foreach (var user in restaurantUsers)
            {
                if (await _userManager.IsInRoleAsync(
                    user,
                    "Kitchen"))
                {
                    kitchenUsers.Add(user);
                }
            }

            return View(
                "~/Areas/Admin/Views/Staff/Index.cshtml",
                kitchenUsers);
        }

        // -----------------------------------------------
        // CREATE
        // -----------------------------------------------

        [HttpGet]
        public IActionResult Create()
        {
            return View(
                "~/Areas/Admin/Views/Staff/Create.cshtml",
                new CreateKitchenUserViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            CreateKitchenUserViewModel model)
        {
            var admin = await GetCurrentUserAsync();

            if (admin?.RestaurantId == null)
            {
                return Forbid();
            }

            if (!ModelState.IsValid)
            {
                return View(
                    "~/Areas/Admin/Views/Staff/Create.cshtml",
                    model);
            }

            var existingUser =
                await _userManager.FindByEmailAsync(
                    model.Email);

            if (existingUser != null)
            {
                ModelState.AddModelError(
                    nameof(model.Email),
                    "An account with this email already exists.");

                return View(
                    "~/Areas/Admin/Views/Staff/Create.cshtml",
                    model);
            }

            var kitchenUser =
                new ApplicationUser
                {
                    UserName =
                        model.Email.Trim(),

                    Email =
                        model.Email.Trim(),

                    FullName =
                        model.FullName.Trim(),

                    EmailConfirmed =
                        true,

                    RestaurantId =
                        admin.RestaurantId
                };

            var result =
                await _userManager.CreateAsync(
                    kitchenUser,
                    model.Password);

            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        error.Description);
                }

                return View(
                    "~/Areas/Admin/Views/Staff/Create.cshtml",
                    model);
            }

            var roleResult =
                await _userManager.AddToRoleAsync(
                    kitchenUser,
                    "Kitchen");

            if (!roleResult.Succeeded)
            {
                // Prevent a half-created staff account.
                await _userManager.DeleteAsync(kitchenUser);

                foreach (var error in roleResult.Errors)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        error.Description);
                }

                return View(
                    "~/Areas/Admin/Views/Staff/Create.cshtml",
                    model);
            }

            TempData["Success"] =
                "Kitchen user created successfully.";

            return RedirectToAction(nameof(Index));
        }

        // -----------------------------------------------
        // EDIT KITCHEN USER
        // -----------------------------------------------

        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            var kitchenUser = await GetRestaurantKitchenUserAsync(id);
            if (kitchenUser == null)
            {
                return NotFound();
            }

            var model = new EditKitchenUserViewModel
            {
                Id = kitchenUser.Id,
                FullName = kitchenUser.FullName ?? string.Empty,
                Email = kitchenUser.Email ?? string.Empty
            };

            return View("~/Areas/Admin/Views/Staff/Edit.cshtml", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(EditKitchenUserViewModel model)
        {
            var kitchenUser = await GetRestaurantKitchenUserAsync(model.Id);
            if (kitchenUser == null)
            {
                return NotFound();
            }

            model.FullName = model.FullName?.Trim() ?? string.Empty;
            model.Email = model.Email?.Trim() ?? string.Empty;

            if (!ModelState.IsValid)
            {
                return View("~/Areas/Admin/Views/Staff/Edit.cshtml", model);
            }

            var existingEmailUser = await _userManager.FindByEmailAsync(model.Email);
            if (existingEmailUser != null && existingEmailUser.Id != kitchenUser.Id)
            {
                ModelState.AddModelError(nameof(model.Email), "This email address is already used by another account.");
                return View("~/Areas/Admin/Views/Staff/Edit.cshtml", model);
            }

            kitchenUser.FullName = model.FullName;

            var updateResult = await _userManager.UpdateAsync(kitchenUser);
            if (!updateResult.Succeeded)
            {
                AddIdentityErrors(updateResult);
                return View("~/Areas/Admin/Views/Staff/Edit.cshtml", model);
            }

            if (!string.Equals(kitchenUser.Email, model.Email, StringComparison.OrdinalIgnoreCase))
            {
                var emailResult = await _userManager.SetEmailAsync(kitchenUser, model.Email);
                if (!emailResult.Succeeded)
                {
                    AddIdentityErrors(emailResult);
                    return View("~/Areas/Admin/Views/Staff/Edit.cshtml", model);
                }

                var userNameResult = await _userManager.SetUserNameAsync(kitchenUser, model.Email);
                if (!userNameResult.Succeeded)
                {
                    AddIdentityErrors(userNameResult);
                    return View("~/Areas/Admin/Views/Staff/Edit.cshtml", model);
                }

                kitchenUser.EmailConfirmed = true;
                await _userManager.UpdateAsync(kitchenUser);
            }

            if (!string.IsNullOrWhiteSpace(model.NewPassword))
            {
                var resetToken = await _userManager.GeneratePasswordResetTokenAsync(kitchenUser);
                var passwordResult = await _userManager.ResetPasswordAsync(kitchenUser, resetToken, model.NewPassword);
                if (!passwordResult.Succeeded)
                {
                    AddIdentityErrors(passwordResult);
                    return View("~/Areas/Admin/Views/Staff/Edit.cshtml", model);
                }
            }

            TempData["Success"] = "Kitchen staff details updated successfully.";
            return RedirectToAction(nameof(Index));
        }

        // -----------------------------------------------
        // DELETE KITCHEN USER
        // -----------------------------------------------

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            var kitchenUser = await GetRestaurantKitchenUserAsync(id);
            if (kitchenUser == null)
            {
                return NotFound();
            }

            var result = await _userManager.DeleteAsync(kitchenUser);
            if (!result.Succeeded)
            {
                TempData["Error"] = string.Join(" ", result.Errors.Select(e => e.Description));
                return RedirectToAction(nameof(Index));
            }

            TempData["Success"] = "Kitchen staff account deleted successfully.";
            return RedirectToAction(nameof(Index));
        }

        private async Task<ApplicationUser?> GetRestaurantKitchenUserAsync(string? id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return null;
            }

            var admin = await GetCurrentUserAsync();
            if (admin?.RestaurantId == null || admin.Id == id)
            {
                return null;
            }

            var kitchenUser = await _userManager.Users
                .FirstOrDefaultAsync(u => u.Id == id && u.RestaurantId == admin.RestaurantId);

            if (kitchenUser == null || !await _userManager.IsInRoleAsync(kitchenUser, "Kitchen"))
            {
                return null;
            }

            return kitchenUser;
        }

        private void AddIdentityErrors(IdentityResult result)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
        }

    }
}