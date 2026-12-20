using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StayBnb.Data;
using StayBnb.Models;
using StayBnb.Services;
using StayBnb.ViewModels;

namespace StayBnb.Controllers
{
    // "Become a Host": a Guest applies with a property and at least one image
    [Authorize(Roles = RoleSeeder.Guest)]
    public class HostApplicationController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly HostApplicationService _hostApplications;

        public HostApplicationController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            HostApplicationService hostApplications)
        {
            _context = context;
            _userManager = userManager;
            _hostApplications = hostApplications;
        }

        public async Task<IActionResult> Create()
        {
            var userId = _userManager.GetUserId(User)!;

            // Only one application can wait for review at a time
            if (await _hostApplications.HasPendingApplicationAsync(userId))
            {
                TempData["Info"] = "Your application is already being reviewed.";
                return RedirectToAction(nameof(Status));
            }

            var model = new PropertyFormViewModel
            {
                AllAmenities = await GetAmenitiesAsync()
            };

            return View(model);
        }

        [HttpPost, ValidateAntiForgeryToken]
        [RequestSizeLimit(30 * 1024 * 1024)]
        public async Task<IActionResult> Create(PropertyFormViewModel model)
        {
            // An application is incomplete without at least one image
            if (model.Images == null || model.Images.Count == 0)
            {
                ModelState.AddModelError(nameof(model.Images), "Please upload at least one photo of your property.");
            }

            if (!ModelState.IsValid)
            {
                model.AllAmenities = await GetAmenitiesAsync();
                return View(model);
            }

            try
            {
                var userId = _userManager.GetUserId(User)!;
                await _hostApplications.SubmitAsync(userId, model.ToEntity(), model.Images, model.SelectedAmenityIds);
            }
            catch (InvalidOperationException ex)
            {
                // Invalid image, already pending, etc.
                ModelState.AddModelError(string.Empty, ex.Message);
                model.AllAmenities = await GetAmenitiesAsync();
                return View(model);
            }

            TempData["Success"] = "Your application has been submitted! An admin will review it soon.";
            return RedirectToAction(nameof(Status));
        }

        // "Host Application Status" link in the guest navbar
        public async Task<IActionResult> Status()
        {
            var userId = _userManager.GetUserId(User)!;

            var model = new HostApplicationStatusViewModel
            {
                Applications = await _hostApplications.GetForUserAsync(userId)
            };

            return View(model);
        }

        private async Task<List<Amenity>> GetAmenitiesAsync()
        {
            return await _context.Amenities.OrderBy(a => a.Name).ToListAsync();
        }
    }
}