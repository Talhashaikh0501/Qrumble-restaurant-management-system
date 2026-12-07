using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using RestaurantQR.Models;
using RestaurantQR.ViewModels;

namespace RestaurantQR.Areas.SuperAdmin.Controllers
{
    [Area("SuperAdmin")]
    [Authorize(Roles = "SuperAdmin")]
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;

        public AccountController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager)
        {
            _userManager = userManager;
            _signInManager = signInManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Challenge();
            }

            return View(
                "~/Areas/SuperAdmin/Views/Account/Index.cshtml",
                new SuperAdminAccountViewModel
                {
                    CurrentEmail = user.Email ?? string.Empty
                });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateEmail(
            string newEmail,
            string currentPassword)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Challenge();
            }

            newEmail = (newEmail ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(newEmail) ||
                !new EmailAddressAttribute().IsValid(newEmail))
            {
                TempData["ErrorMessage"] = "Enter a valid email address.";
                return RedirectToAction(nameof(Index));
            }

            if (string.IsNullOrWhiteSpace(currentPassword) ||
                !await _userManager.CheckPasswordAsync(user, currentPassword))
            {
                TempData["ErrorMessage"] = "Your current password is incorrect.";
                return RedirectToAction(nameof(Index));
            }

            var existingUser = await _userManager.FindByEmailAsync(newEmail);

            if (existingUser != null && existingUser.Id != user.Id)
            {
                TempData["ErrorMessage"] = "That email address is already in use.";
                return RedirectToAction(nameof(Index));
            }

            var oldEmail = user.Email;
            var emailResult = await _userManager.SetEmailAsync(user, newEmail);

            if (!emailResult.Succeeded)
            {
                TempData["ErrorMessage"] = string.Join(
                    " ",
                    emailResult.Errors.Select(error => error.Description));
                return RedirectToAction(nameof(Index));
            }

            // Qrumble uses the email address as the login username.
            var usernameResult = await _userManager.SetUserNameAsync(user, newEmail);

            if (!usernameResult.Succeeded)
            {
                if (!string.IsNullOrWhiteSpace(oldEmail))
                {
                    await _userManager.SetEmailAsync(user, oldEmail);
                }

                TempData["ErrorMessage"] = string.Join(
                    " ",
                    usernameResult.Errors.Select(error => error.Description));
                return RedirectToAction(nameof(Index));
            }

            await _signInManager.RefreshSignInAsync(user);

            TempData["SuccessMessage"] =
                "SuperAdmin email and login ID updated successfully.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(
            string currentPassword,
            string newPassword,
            string confirmPassword)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Challenge();
            }

            if (string.IsNullOrWhiteSpace(currentPassword) ||
                string.IsNullOrWhiteSpace(newPassword) ||
                string.IsNullOrWhiteSpace(confirmPassword))
            {
                TempData["ErrorMessage"] = "Complete all password fields.";
                return RedirectToAction(nameof(Index));
            }

            if (!string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
            {
                TempData["ErrorMessage"] = "The new password and confirmation do not match.";
                return RedirectToAction(nameof(Index));
            }

            var result = await _userManager.ChangePasswordAsync(
                user,
                currentPassword,
                newPassword);

            if (!result.Succeeded)
            {
                TempData["ErrorMessage"] = string.Join(
                    " ",
                    result.Errors.Select(error => error.Description));
                return RedirectToAction(nameof(Index));
            }

            await _signInManager.RefreshSignInAsync(user);

            TempData["SuccessMessage"] = "SuperAdmin password changed successfully.";

            return RedirectToAction(nameof(Index));
        }
    }
}