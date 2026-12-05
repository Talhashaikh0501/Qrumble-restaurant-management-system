using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RestaurantQR.Data;
using RestaurantQR.Models;

namespace RestaurantQR.Areas.SuperAdmin.Controllers
{
    [Area("SuperAdmin")]
    [Authorize(Roles = "SuperAdmin")]
    public class PaymentSettingsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _environment;
        private readonly ILogger<PaymentSettingsController> _logger;

        public PaymentSettingsController(ApplicationDbContext context, IWebHostEnvironment environment, ILogger<PaymentSettingsController> logger)
        {
            _context = context;
            _environment = environment;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var setting = await _context.PlatformPaymentSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == 1);
            return View(setting);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadQrCode(IFormFile? qrCode)
        {
            if (qrCode == null || qrCode.Length == 0)
            {
                TempData["Error"] = "Please select a UPI QR image before saving.";
                return RedirectToAction(nameof(Index));
            }

            var allowedExtensions = new[] { ".png", ".jpg", ".jpeg", ".webp" };
            var extension = Path.GetExtension(qrCode.FileName).ToLowerInvariant();

            if (!allowedExtensions.Contains(extension))
            {
                TempData["Error"] = "Only PNG, JPG, JPEG and WEBP images are allowed.";
                return RedirectToAction(nameof(Index));
            }

            if (qrCode.Length > 5 * 1024 * 1024)
            {
                TempData["Error"] = "The QR image must be 5 MB or smaller.";
                return RedirectToAction(nameof(Index));
            }

            var uploadFolder = Path.Combine(_environment.WebRootPath, "uploads", "payments");
            Directory.CreateDirectory(uploadFolder);

            var fileName = $"upi-{Guid.NewGuid():N}{extension}";
            var physicalPath = Path.Combine(uploadFolder, fileName);
            var relativePath = $"/uploads/payments/{fileName}";

            try
            {
                await using (var stream = new FileStream(physicalPath, FileMode.CreateNew))
                {
                    await qrCode.CopyToAsync(stream);
                }

                var setting = await _context.PlatformPaymentSettings.FirstOrDefaultAsync(x => x.Id == 1);
                var oldPath = setting?.UpiQrImagePath;

                if (setting == null)
                {
                    setting = new PlatformPaymentSetting { Id = 1, UpiQrImagePath = relativePath, UpdatedAt = DateTime.UtcNow };
                    _context.PlatformPaymentSettings.Add(setting);
                }
                else
                {
                    setting.UpiQrImagePath = relativePath;
                    setting.UpdatedAt = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync();

                if (!string.IsNullOrWhiteSpace(oldPath) && oldPath.StartsWith("/uploads/payments/", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        var oldFile = Path.Combine(_environment.WebRootPath, oldPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
                        if (System.IO.File.Exists(oldFile) && !string.Equals(oldFile, physicalPath, StringComparison.OrdinalIgnoreCase))
                            System.IO.File.Delete(oldFile);
                    }
                    catch (Exception cleanupException)
                    {
                        _logger.LogWarning(cleanupException, "The previous UPI QR image could not be removed.");
                    }
                }

                TempData["Success"] = "UPI QR code uploaded successfully. It is saved for subscription checkout.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unable to save the Super Admin UPI QR code.");
                if (System.IO.File.Exists(physicalPath))
                    System.IO.File.Delete(physicalPath);
                TempData["Error"] = "The QR code could not be saved. Please try again.";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}