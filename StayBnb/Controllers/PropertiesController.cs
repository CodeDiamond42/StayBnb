using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StayBnb.Data;
using StayBnb.Models;
using StayBnb.ViewModels;

namespace StayBnb.Controllers
{
    // Public property gallery and property pages (anyone can browse).
    // No [AllowAnonymous] on the class, because that would also switch off the Guest-only rule on ToggleWishlist.
    public class PropertiesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public PropertiesController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // Gallery with filtering by city, property type and number of guests
        [AllowAnonymous]
        public async Task<IActionResult> Index(string? city, PropertyType? type, int? guests)
        {
            var query = _context.HostProperties
                .Include(p => p.Images)
                .Include(p => p.Reviews)
                .Where(p => p.IsActive);

            // "Contains" so the header search finds "Cape" in "Cape Town"
            if (!string.IsNullOrWhiteSpace(city))
            {
                var term = city.Trim();
                query = query.Where(p => p.City.Contains(term) || p.Province.Contains(term));
            }

            if (type.HasValue)
            {
                query = query.Where(p => p.PropertyType == type.Value);
            }

            if (guests.HasValue && guests.Value > 0)
            {
                query = query.Where(p => p.MaxGuests >= guests.Value);
            }

            var model = new PropertySearchViewModel
            {
                City = city,
                PropertyType = type,
                Guests = guests,
                Properties = await query.OrderByDescending(p => p.CreatedAt).ToListAsync(),
                Cities = await _context.HostProperties
                    .Where(p => p.IsActive)
                    .Select(p => p.City)
                    .Distinct()
                    .OrderBy(c => c)
                    .ToListAsync()
            };

            if (User.IsInRole(RoleSeeder.Guest))
            {
                var userId = _userManager.GetUserId(User);
                model.WishlistIds = (await _context.WishlistItems
                    .Where(w => w.UserId == userId)
                    .Select(w => w.PropertyId)
                    .ToListAsync()).ToHashSet();
            }

            return View(model);
        }

        // Single property page with the booking widget (URL: /Properties/View/5, like the brief's screenshot).
        // The C# method is called Details because "View" is already a method on Controller.
        [AllowAnonymous]
        [ActionName("View")]
        public async Task<IActionResult> Details(int id)
        {
            var property = await _context.HostProperties
                .Include(p => p.Host)
                .Include(p => p.Images)
                .Include(p => p.PropertyAmenities)
                    .ThenInclude(pa => pa.Amenity)
                .Include(p => p.Reviews)
                    .ThenInclude(r => r.Reviewer)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (property == null)
            {
                return NotFound();
            }

            var userId = _userManager.GetUserId(User);

            // Inactive listings are only visible to their own host and to admins
            var isOwner = property.HostId == userId;
            var isAdmin = User.IsInRole(RoleSeeder.Admin) || User.IsInRole(RoleSeeder.SuperAdmin);

            if (!property.IsActive && !isOwner && !isAdmin)
            {
                return NotFound();
            }

            var model = new PropertyDetailsViewModel
            {
                Property = property,
                BookingRequest = new BookingRequestViewModel { PropertyId = property.Id },
                CanBook = User.IsInRole(RoleSeeder.Guest) && property.IsActive
            };

            if (userId != null)
            {
                model.IsInWishlist = await _context.WishlistItems
                    .AnyAsync(w => w.UserId == userId && w.PropertyId == id);
            }

            return View(model);
        }

        // Heart icon: add or remove a property from the guest's wishlist
        [HttpPost, Authorize(Roles = RoleSeeder.Guest), ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleWishlist(int id, string? returnUrl)
        {
            var userId = _userManager.GetUserId(User)!;

            var existing = await _context.WishlistItems
                .FirstOrDefaultAsync(w => w.UserId == userId && w.PropertyId == id);

            if (existing != null)
            {
                _context.WishlistItems.Remove(existing);
            }
            else if (await _context.HostProperties.AnyAsync(p => p.Id == id && p.IsActive))
            {
                _context.WishlistItems.Add(new WishlistItem { UserId = userId, PropertyId = id });
            }

            await _context.SaveChangesAsync();

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction("View", new { id });
        }
    }
}