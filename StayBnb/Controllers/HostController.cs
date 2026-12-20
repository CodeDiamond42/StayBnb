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
    // Host Dashboard area: /Host/Dashboard, /Host/Properties, /Host/BookingRequests, ...
    [Authorize(Roles = RoleSeeder.Host)]
    public class HostController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly HostApplicationService _hostApplications;
        private readonly ActivityLogService _activityLog;
        private readonly NotificationService _notifications;
        private readonly FileService _fileService;

        public HostController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            HostApplicationService hostApplications,
            ActivityLogService activityLog,
            NotificationService notifications,
            FileService fileService)
        {
            _context = context;
            _userManager = userManager;
            _hostApplications = hostApplications;
            _activityLog = activityLog;
            _notifications = notifications;
            _fileService = fileService;
        }

        private string CurrentUserId => _userManager.GetUserId(User)!;

        // Dashboard (stats, earnings, recent bookings and reviews)

        public async Task<IActionResult> Dashboard()
        {
            var hostId = CurrentUserId;
            var user = await _userManager.GetUserAsync(User);

            var properties = await _context.HostProperties
                .Where(p => p.HostId == hostId)
                .ToListAsync();

            var bookings = await _context.Bookings
                .Include(b => b.Property)
                .Include(b => b.Guest)
                .Include(b => b.Payment)
                .Where(b => b.Property!.HostId == hostId)
                .ToListAsync();

            var reviews = await _context.Reviews
                .Include(r => r.Reviewer)
                .Include(r => r.Property)
                .Where(r => r.Property!.HostId == hostId)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            var monthStart = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);

            // Earnings = paid bookings that weren't cancelled
            var paid = bookings
                .Where(b => b.Payment?.Status == PaymentStatus.Paid)
                .ToList();

            var model = new HostDashboardViewModel
            {
                HostName = user?.FullName ?? "Host",
                TotalProperties = properties.Count,
                ActiveProperties = properties.Count(p => p.IsActive),
                TotalBookings = bookings.Count,
                BookingsThisMonth = bookings.Count(b => b.CreatedAt >= monthStart),
                PendingRequests = bookings.Count(b => b.Status == BookingStatus.Pending),
                TotalEarnings = paid.Sum(b => b.TotalPrice),
                EarningsThisMonth = paid.Where(b => b.Payment!.PaidAt >= monthStart).Sum(b => b.TotalPrice),
                AverageRating = reviews.Count == 0 ? 0 : Math.Round(reviews.Average(r => r.Rating), 1),
                ReviewCount = reviews.Count,
                CheckInsToVerify = await _context.GuestCheckIns.CountAsync(g =>
                    g.Booking!.Property!.HostId == hostId && g.Status == CheckInStatus.Submitted),
                RecentBookings = bookings.OrderByDescending(b => b.CreatedAt).Take(5).ToList(),
                UpcomingStays = bookings
                    .Where(b => b.CheckInDate >= DateTime.Today &&
                                (b.Status == BookingStatus.Approved || b.Status == BookingStatus.CheckedIn))
                    .OrderBy(b => b.CheckInDate)
                    .Take(5)
                    .ToList(),
                RecentReviews = reviews.Take(5).ToList()
            };

            // Last 6 months of earnings for the chart
            for (int i = 5; i >= 0; i--)
            {
                var start = monthStart.AddMonths(-i);
                var end = start.AddMonths(1);
                var amount = paid
                    .Where(b => b.Payment!.PaidAt >= start && b.Payment.PaidAt < end)
                    .Sum(b => b.TotalPrice);

                model.MonthlyEarnings.Add((start.ToString("MMM yyyy"), amount));
            }

            return View(model);
        }

        // My Properties

        public async Task<IActionResult> Properties()
        {
            var properties = await _context.HostProperties
                .Include(p => p.Images)
                .Include(p => p.Bookings)
                .Include(p => p.Reviews)
                .Include(p => p.HostApplications)
                .Where(p => p.HostId == CurrentUserId)
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();

            return View(properties);
        }

        // Add New Property (goes to the admin for approval, like the first application)
        public async Task<IActionResult> CreateProperty()
        {
            var model = new PropertyFormViewModel { AllAmenities = await GetAmenitiesAsync() };
            return View("PropertyForm", model);
        }

        [HttpPost, ValidateAntiForgeryToken]
        [RequestSizeLimit(30 * 1024 * 1024)]
        public async Task<IActionResult> CreateProperty(PropertyFormViewModel model)
        {
            if (model.Images == null || model.Images.Count == 0)
            {
                ModelState.AddModelError(nameof(model.Images), "Please upload at least one photo of your property.");
            }

            if (!ModelState.IsValid)
            {
                model.AllAmenities = await GetAmenitiesAsync();
                return View("PropertyForm", model);
            }

            try
            {
                await _hostApplications.SubmitAsync(CurrentUserId, model.ToEntity(), model.Images, model.SelectedAmenityIds);
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                model.AllAmenities = await GetAmenitiesAsync();
                return View("PropertyForm", model);
            }

            TempData["Success"] = "Your new property was submitted and is waiting for admin approval.";
            return RedirectToAction(nameof(Properties));
        }

        public async Task<IActionResult> EditProperty(int id)
        {
            var property = await GetOwnPropertyAsync(id);
            if (property == null)
            {
                return NotFound();
            }

            var model = PropertyFormViewModel.FromEntity(property);
            model.AllAmenities = await GetAmenitiesAsync();

            return View("PropertyForm", model);
        }

        [HttpPost, ValidateAntiForgeryToken]
        [RequestSizeLimit(30 * 1024 * 1024)]
        public async Task<IActionResult> EditProperty(int id, PropertyFormViewModel model)
        {
            var property = await GetOwnPropertyAsync(id);
            if (property == null)
            {
                return NotFound();
            }

            // A listing must always keep at least one image
            var remainingImages = property.Images.Count(i => !model.RemoveImageIds.Contains(i.Id));
            var newImages = model.Images?.Count ?? 0;

            if (remainingImages + newImages == 0)
            {
                ModelState.AddModelError(nameof(model.Images), "Your property must have at least one photo.");
            }

            if (model.Images != null)
            {
                foreach (var image in model.Images)
                {
                    var error = _fileService.ValidateImage(image);
                    if (error != null)
                    {
                        ModelState.AddModelError(nameof(model.Images), error);
                    }
                }
            }

            if (!ModelState.IsValid)
            {
                model.Id = id;
                model.ExistingImages = property.Images.ToList();
                model.AllAmenities = await GetAmenitiesAsync();
                return View("PropertyForm", model);
            }

            model.ApplyTo(property);

            // Remove ticked images
            foreach (var image in property.Images.Where(i => model.RemoveImageIds.Contains(i.Id)).ToList())
            {
                _fileService.DeletePropertyImage(image.ImageUrl);
                _context.PropertyImages.Remove(image);
            }

            // Add new images
            if (model.Images != null)
            {
                foreach (var file in model.Images)
                {
                    var url = await _fileService.SavePropertyImageAsync(file);
                    property.Images.Add(new PropertyImage { ImageUrl = url });
                }
            }

            // Make sure exactly one image is the cover
            var kept = property.Images.Where(i => !model.RemoveImageIds.Contains(i.Id)).ToList();
            if (kept.Count > 0 && !kept.Any(i => i.IsCover))
            {
                kept[0].IsCover = true;
            }

            // Replace amenities
            _context.PropertyAmenities.RemoveRange(property.PropertyAmenities);
            foreach (var amenityId in model.SelectedAmenityIds.Distinct())
            {
                property.PropertyAmenities.Add(new PropertyAmenity { PropertyId = property.Id, AmenityId = amenityId });
            }

            await _context.SaveChangesAsync();

            await _activityLog.LogAsync(CurrentUserId, "PropertyUpdated", ActivityType.PropertyUpdate,
                $"Property #{property.Id} '{property.Title}'");

            TempData["Success"] = "Your property has been updated.";
            return RedirectToAction(nameof(Properties));
        }

        // Activate / Deactivate (only for properties an admin has approved)
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            var property = await GetOwnPropertyAsync(id);
            if (property == null)
            {
                return NotFound();
            }

            var approved = property.HostApplications.Any(a => a.Status == ApplicationStatus.Approved);
            if (!approved)
            {
                TempData["Error"] = "This property can be activated once an admin has approved it.";
                return RedirectToAction(nameof(Properties));
            }

            property.IsActive = !property.IsActive;
            await _context.SaveChangesAsync();

            await _activityLog.LogAsync(CurrentUserId,
                property.IsActive ? "PropertyActivated" : "PropertyDeactivated",
                ActivityType.PropertyUpdate, $"Property #{property.Id} '{property.Title}'");

            TempData["Success"] = property.IsActive
                ? $"'{property.Title}' is now visible to guests."
                : $"'{property.Title}' has been hidden from guests.";

            return RedirectToAction(nameof(Properties));
        }

        // Booking Requests

        public async Task<IActionResult> BookingRequests(BookingStatus? status)
        {
            var query = _context.Bookings
                .Include(b => b.Property)
                .Include(b => b.Guest)
                .Include(b => b.Payment)
                .Include(b => b.GuestCheckIn)
                .Where(b => b.Property!.HostId == CurrentUserId);

            if (status.HasValue)
            {
                query = query.Where(b => b.Status == status.Value);
            }

            ViewData["Status"] = status;

            var bookings = await query
                .OrderBy(b => b.Status == BookingStatus.Pending ? 0 : 1)
                .ThenByDescending(b => b.CreatedAt)
                .ToListAsync();

            return View(bookings);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveBooking(int id)
        {
            var booking = await GetOwnBookingAsync(id);
            if (booking == null)
            {
                return NotFound();
            }

            if (booking.Status != BookingStatus.Pending)
            {
                TempData["Error"] = "Only pending requests can be approved.";
                return RedirectToAction(nameof(BookingRequests));
            }

            if (await BookingsController.HasOverlapAsync(_context, booking.PropertyId,
                    booking.CheckInDate, booking.CheckOutDate, booking.Id))
            {
                TempData["Error"] = "You already approved another booking for these dates.";
                return RedirectToAction(nameof(BookingRequests));
            }

            booking.Status = BookingStatus.Approved;
            await _context.SaveChangesAsync();

            await _activityLog.LogAsync(CurrentUserId, "BookingApproved", ActivityType.BookingStatusChange,
                $"Booking #{booking.Id}: Pending -> Approved");

            await _notifications.CreateAsync(booking.GuestId, "Booking Approved",
                $"Your booking for '{booking.Property!.Title}' was approved! Please complete payment to secure it.",
                NotificationType.BookingApproved, $"/Bookings/Payment/{booking.Id}");

            TempData["Success"] = "Booking approved.";
            return RedirectToAction(nameof(BookingRequests));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectBooking(int id, string? reason)
        {
            var booking = await GetOwnBookingAsync(id);
            if (booking == null)
            {
                return NotFound();
            }

            if (booking.Status != BookingStatus.Pending)
            {
                TempData["Error"] = "Only pending requests can be rejected.";
                return RedirectToAction(nameof(BookingRequests));
            }

            booking.Status = BookingStatus.Rejected;
            await _context.SaveChangesAsync();

            await _activityLog.LogAsync(CurrentUserId, "BookingRejected", ActivityType.BookingStatusChange,
                $"Booking #{booking.Id}: Pending -> Rejected" + (string.IsNullOrWhiteSpace(reason) ? "" : $" ({reason})"));

            await _notifications.CreateAsync(booking.GuestId, "Booking Rejected",
                $"Unfortunately your booking for '{booking.Property!.Title}' was declined."
                    + (string.IsNullOrWhiteSpace(reason) ? "" : $" Reason: {reason}"),
                NotificationType.BookingRejected, $"/Bookings/Details/{booking.Id}");

            TempData["Success"] = "Booking rejected.";
            return RedirectToAction(nameof(BookingRequests));
        }

        // Mark a checked-in stay as finished
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CompleteBooking(int id)
        {
            var booking = await GetOwnBookingAsync(id);
            if (booking == null)
            {
                return NotFound();
            }

            if (booking.Status != BookingStatus.CheckedIn)
            {
                TempData["Error"] = "Only checked-in stays can be completed.";
                return RedirectToAction(nameof(BookingRequests));
            }

            booking.Status = BookingStatus.Completed;
            await _context.SaveChangesAsync();

            await _activityLog.LogAsync(CurrentUserId, "BookingCompleted", ActivityType.BookingStatusChange,
                $"Booking #{booking.Id}: CheckedIn -> Completed");

            await _notifications.CreateAsync(booking.GuestId, "Thanks for staying!",
                $"Your stay at '{booking.Property!.Title}' is complete. We'd love a review.",
                NotificationType.General, $"/Bookings/Details/{booking.Id}");

            TempData["Success"] = "Stay marked as completed.";
            return RedirectToAction(nameof(BookingRequests));
        }

        // Check-in process setup (rules and required documents per property)

        public async Task<IActionResult> CheckInSetup(int id)
        {
            var property = await _context.HostProperties
                .Include(p => p.CheckInProcess)
                .FirstOrDefaultAsync(p => p.Id == id && p.HostId == CurrentUserId);

            if (property == null)
            {
                return NotFound();
            }

            var process = property.CheckInProcess;

            var model = new CheckInProcessFormViewModel
            {
                PropertyId = property.Id,
                PropertyTitle = property.Title,
                Title = process?.Title ?? $"Check-in for {property.Title}",
                Steps = process?.GetSteps() ?? CheckInProcess.DefaultSteps()
            };

            return View(model);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CheckInSetup(CheckInProcessFormViewModel model)
        {
            var property = await _context.HostProperties
                .Include(p => p.CheckInProcess)
                .FirstOrDefaultAsync(p => p.Id == model.PropertyId && p.HostId == CurrentUserId);

            if (property == null)
            {
                return NotFound();
            }

            // Ignore empty rows from the form
            var steps = (model.Steps ?? new List<CheckInStep>())
                .Where(s => !string.IsNullOrWhiteSpace(s.Title))
                .Select((s, index) => new CheckInStep
                {
                    Order = index + 1,
                    Title = s.Title.Trim(),
                    Instructions = s.Instructions?.Trim() ?? string.Empty,
                    RequiresDocument = s.RequiresDocument,
                    DocumentType = s.RequiresDocument ? (s.DocumentType ?? "ID or Passport") : null
                })
                .ToList();

            if (steps.Count == 0)
            {
                ModelState.AddModelError(string.Empty, "Add at least one check-in step.");
            }

            if (!steps.Any(s => s.RequiresDocument))
            {
                ModelState.AddModelError(string.Empty, "At least one step must ask the guest for an ID or passport.");
            }

            if (!ModelState.IsValid)
            {
                model.PropertyTitle = property.Title;
                model.Steps = steps.Count > 0 ? steps : CheckInProcess.DefaultSteps();
                return View(model);
            }

            var process = property.CheckInProcess;
            if (process == null)
            {
                process = new CheckInProcess { PropertyId = property.Id };
                _context.CheckInProcesses.Add(process);
            }

            process.Title = model.Title.Trim();
            process.SetSteps(steps);

            await _context.SaveChangesAsync();

            await _activityLog.LogAsync(CurrentUserId, "CheckInProcessUpdated", ActivityType.PropertyUpdate,
                $"Property #{property.Id}: {steps.Count} steps");

            TempData["Success"] = "Check-in process saved.";
            return RedirectToAction(nameof(Properties));
        }

        // Guest documents: review and verify check-ins

        public async Task<IActionResult> GuestDocuments()
        {
            var checkIns = await _context.GuestCheckIns
                .Include(g => g.Documents)
                .Include(g => g.Booking)
                    .ThenInclude(b => b!.Guest)
                .Include(g => g.Booking)
                    .ThenInclude(b => b!.Property)
                .Where(g => g.Booking!.Property!.HostId == CurrentUserId && g.Status != CheckInStatus.NotStarted)
                .OrderBy(g => g.Status == CheckInStatus.Submitted ? 0 : 1)
                .ThenByDescending(g => g.SubmittedAt)
                .ToListAsync();

            return View(checkIns);
        }

        // Streams a private document to the host who owns the booking's property
        public async Task<IActionResult> ViewDocument(int id)
        {
            var document = await _context.GuestDocuments
                .Include(d => d.GuestCheckIn)
                    .ThenInclude(g => g!.Booking)
                        .ThenInclude(b => b!.Property)
                .FirstOrDefaultAsync(d => d.Id == id);

            if (document == null || document.GuestCheckIn?.Booking?.Property?.HostId != CurrentUserId)
            {
                return NotFound();
            }

            var path = _fileService.GetGuestDocumentPath(document.FileName);
            if (path == null)
            {
                return NotFound();
            }

            return PhysicalFile(path, FileService.GetContentType(document.FileName));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyCheckIn(int id, bool approve, string? reason)
        {
            var checkIn = await _context.GuestCheckIns
                .Include(g => g.Documents)
                .Include(g => g.Booking)
                    .ThenInclude(b => b!.Property)
                .FirstOrDefaultAsync(g => g.Id == id && g.Booking!.Property!.HostId == CurrentUserId);

            if (checkIn == null)
            {
                return NotFound();
            }

            if (checkIn.Status != CheckInStatus.Submitted)
            {
                TempData["Error"] = "This check-in isn't waiting for verification.";
                return RedirectToAction(nameof(GuestDocuments));
            }

            var booking = checkIn.Booking!;

            if (approve)
            {
                foreach (var document in checkIn.Documents)
                {
                    document.Status = DocumentStatus.Verified;
                    document.VerifiedAt = DateTime.UtcNow;
                }

                checkIn.Status = CheckInStatus.Verified;
                checkIn.CompletedAt = DateTime.UtcNow;

                // Approved -> CheckedIn
                booking.Status = BookingStatus.CheckedIn;

                await _context.SaveChangesAsync();

                await _activityLog.LogAsync(CurrentUserId, "CheckInVerified", ActivityType.DocumentVerification,
                    $"Booking #{booking.Id}: Approved -> CheckedIn");

                await _notifications.CreateAsync(booking.GuestId, "Check-in Complete",
                    $"Your documents were verified. Enjoy your stay at '{booking.Property!.Title}'!",
                    NotificationType.DocumentVerified, $"/Bookings/Details/{booking.Id}");

                TempData["Success"] = "Documents verified and guest checked in.";
            }
            else
            {
                foreach (var document in checkIn.Documents)
                {
                    document.Status = DocumentStatus.Rejected;
                    document.RejectionReason = reason;
                }

                checkIn.Status = CheckInStatus.Rejected;

                await _context.SaveChangesAsync();

                await _activityLog.LogAsync(CurrentUserId, "CheckInRejected", ActivityType.DocumentVerification,
                    $"Booking #{booking.Id}" + (string.IsNullOrWhiteSpace(reason) ? "" : $": {reason}"));

                await _notifications.CreateAsync(booking.GuestId, "Check-in Documents Rejected",
                    "The host couldn't verify your documents. Please upload them again."
                        + (string.IsNullOrWhiteSpace(reason) ? "" : $" Reason: {reason}"),
                    NotificationType.CheckIn, $"/Bookings/CheckIn/{booking.Id}");

                TempData["Success"] = "Documents rejected. The guest has been asked to upload them again.";
            }

            return RedirectToAction(nameof(GuestDocuments));
        }

        // Private helpers

        private async Task<HostProperty?> GetOwnPropertyAsync(int id)
        {
            return await _context.HostProperties
                .Include(p => p.Images)
                .Include(p => p.PropertyAmenities)
                .Include(p => p.HostApplications)
                .FirstOrDefaultAsync(p => p.Id == id && p.HostId == CurrentUserId);
        }

        private async Task<Booking?> GetOwnBookingAsync(int id)
        {
            return await _context.Bookings
                .Include(b => b.Property)
                .FirstOrDefaultAsync(b => b.Id == id && b.Property!.HostId == CurrentUserId);
        }

        private async Task<List<Amenity>> GetAmenitiesAsync()
        {
            return await _context.Amenities.OrderBy(a => a.Name).ToListAsync();
        }
    }
}