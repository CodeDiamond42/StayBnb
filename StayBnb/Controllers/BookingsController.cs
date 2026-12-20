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
    // Guest side of bookings: request, pay, my trips, check-in and reviews
    [Authorize(Roles = RoleSeeder.Guest)]
    public class BookingsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ActivityLogService _activityLog;
        private readonly NotificationService _notifications;
        private readonly FileService _fileService;

        public BookingsController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            ActivityLogService activityLog,
            NotificationService notifications,
            FileService fileService)
        {
            _context = context;
            _userManager = userManager;
            _activityLog = activityLog;
            _notifications = notifications;
            _fileService = fileService;
        }

        private string CurrentUserId => _userManager.GetUserId(User)!;

        // My Trips

        public async Task<IActionResult> Index()
        {
            var bookings = await _context.Bookings
                .Include(b => b.Property)
                    .ThenInclude(p => p!.Images)
                .Include(b => b.Payment)
                .Include(b => b.GuestCheckIn)
                .Where(b => b.GuestId == CurrentUserId)
                .OrderByDescending(b => b.CheckInDate)
                .ToListAsync();

            return View(bookings);
        }

        public async Task<IActionResult> Details(int id)
        {
            var booking = await GetOwnBookingAsync(id);
            return booking == null ? NotFound() : View(booking);
        }

        // Request a booking: GET shows the price breakdown, POST creates the booking

        public async Task<IActionResult> Create(BookingRequestViewModel request)
        {
            var property = await _context.HostProperties
                .Include(p => p.Images)
                .FirstOrDefaultAsync(p => p.Id == request.PropertyId && p.IsActive);

            if (property == null)
            {
                return NotFound();
            }

            var error = await ValidateRequestAsync(property, request);
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction("View", "Properties", new { id = property.Id });
            }

            return View(BuildSummary(property, request));
        }

        [HttpPost, ActionName("Create"), ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateConfirmed(BookingRequestViewModel request)
        {
            var property = await _context.HostProperties
                .Include(p => p.Images)
                .FirstOrDefaultAsync(p => p.Id == request.PropertyId && p.IsActive);

            if (property == null)
            {
                return NotFound();
            }

            var error = await ValidateRequestAsync(property, request);
            if (error != null)
            {
                ModelState.AddModelError(string.Empty, error);
                return View("Create", BuildSummary(property, request));
            }

            var booking = new Booking
            {
                PropertyId = property.Id,
                GuestId = CurrentUserId,
                CheckInDate = request.CheckInDate.Date,
                CheckOutDate = request.CheckOutDate.Date,
                NumberOfGuests = request.NumberOfGuests,
                Status = BookingStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };

            // TotalPrice = (PricePerNight x Nights) + CleaningFee + ServiceFee
            booking.ApplyPricing(property);

            _context.Bookings.Add(booking);
            await _context.SaveChangesAsync();

            await _activityLog.LogAsync(CurrentUserId, "BookingRequested", ActivityType.BookingStatusChange,
                $"Booking #{booking.Id} for '{property.Title}' ({booking.CheckInDate:yyyy-MM-dd} to {booking.CheckOutDate:yyyy-MM-dd})");

            await _notifications.CreateAsync(property.HostId, "New Booking Request",
                $"You have a new booking request for '{property.Title}' from {booking.CheckInDate:dd MMM} to {booking.CheckOutDate:dd MMM}.",
                NotificationType.BookingRequest, "/Host/BookingRequests");

            await _notifications.CreateAsync(CurrentUserId, "Booking Request Sent",
                $"Your request for '{property.Title}' has been sent to the host.",
                NotificationType.BookingRequest, $"/Bookings/Details/{booking.Id}");

            TempData["Success"] = "Your booking request has been sent to the host.";
            return RedirectToAction(nameof(Details), new { id = booking.Id });
        }

        // Cancel (only before check-in)

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            var booking = await GetOwnBookingAsync(id);
            if (booking == null)
            {
                return NotFound();
            }

            if (booking.Status != BookingStatus.Pending && booking.Status != BookingStatus.Approved)
            {
                TempData["Error"] = "This booking can no longer be cancelled.";
                return RedirectToAction(nameof(Details), new { id });
            }

            booking.Status = BookingStatus.Cancelled;

            if (booking.Payment?.Status == PaymentStatus.Paid)
            {
                booking.Payment.Status = PaymentStatus.Refunded;
            }

            await _context.SaveChangesAsync();

            await _activityLog.LogAsync(CurrentUserId, "BookingCancelled", ActivityType.BookingStatusChange,
                $"Booking #{booking.Id}");

            await _notifications.CreateAsync(booking.Property!.HostId, "Booking Cancelled",
                $"The guest cancelled their booking for '{booking.Property.Title}' ({booking.CheckInDate:dd MMM}).",
                NotificationType.General, "/Host/BookingRequests");

            TempData["Success"] = "Your booking has been cancelled.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // Payment (simulated, after the host approves)

        public async Task<IActionResult> Payment(int id)
        {
            var booking = await GetOwnBookingAsync(id);
            if (booking == null)
            {
                return NotFound();
            }

            var error = PaymentError(booking);
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Details), new { id });
            }

            return View(new PaymentViewModel { BookingId = id, Booking = booking });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Payment(PaymentViewModel model)
        {
            var booking = await GetOwnBookingAsync(model.BookingId);
            if (booking == null)
            {
                return NotFound();
            }

            var error = PaymentError(booking);
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Details), new { id = booking.Id });
            }

            if (!ModelState.IsValid)
            {
                model.Booking = booking;
                return View(model);
            }

            // Card details are only validated, never saved
            booking.Payment ??= new Payment { BookingId = booking.Id, CreatedAt = DateTime.UtcNow };
            booking.Payment.Amount = booking.TotalPrice;
            booking.Payment.Status = PaymentStatus.Paid;
            booking.Payment.PaidAt = DateTime.UtcNow;
            booking.Payment.Reference = $"STB-{DateTime.UtcNow:yyyyMMdd}-{booking.Id:D4}";

            await _context.SaveChangesAsync();

            await _activityLog.LogAsync(CurrentUserId, "PaymentCompleted", ActivityType.Payment,
                $"Booking #{booking.Id}, R{booking.TotalPrice:N2}, ref {booking.Payment.Reference}");

            await _notifications.CreateAsync(booking.Property!.HostId, "Payment Received",
                $"Payment of R{booking.TotalPrice:N2} was received for '{booking.Property.Title}'.",
                NotificationType.PaymentReceived, "/Host/BookingRequests");

            await _notifications.CreateAsync(CurrentUserId, "Payment Successful",
                $"Your payment for '{booking.Property.Title}' was successful. You can now complete check-in.",
                NotificationType.PaymentReceived, $"/Bookings/CheckIn/{booking.Id}");

            TempData["Success"] = "Payment successful! You can now complete your check-in.";
            return RedirectToAction(nameof(Details), new { id = booking.Id });
        }

        // Check-in (multi-step, following the host's CheckInProcess)

        public async Task<IActionResult> CheckIn(int id)
        {
            var booking = await GetOwnBookingAsync(id);
            if (booking == null)
            {
                return NotFound();
            }

            var error = CheckInError(booking);
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Details), new { id });
            }

            var checkIn = await GetOrCreateCheckInAsync(booking);

            // A rejected check-in starts again from the first step
            if (checkIn.Status == CheckInStatus.Rejected)
            {
                checkIn.Status = CheckInStatus.InProgress;
                checkIn.CurrentStep = 1;
                await _context.SaveChangesAsync();
            }

            return View(BuildCheckInModel(booking, checkIn));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CheckIn(CheckInViewModel model)
        {
            var booking = await GetOwnBookingAsync(model.BookingId);
            if (booking == null)
            {
                return NotFound();
            }

            var error = CheckInError(booking);
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Details), new { id = booking.Id });
            }

            var checkIn = await GetOrCreateCheckInAsync(booking);

            if (checkIn.Status == CheckInStatus.Submitted || checkIn.Status == CheckInStatus.Verified)
            {
                return RedirectToAction(nameof(CheckIn), new { id = booking.Id });
            }

            var steps = checkIn.CheckInProcess!.GetSteps();
            var view = BuildCheckInModel(booking, checkIn);
            var step = view.Step;

            // Back button
            if (model.Direction == "back")
            {
                checkIn.CurrentStep = Math.Max(1, checkIn.CurrentStep - 1);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(CheckIn), new { id = booking.Id });
            }

            if (step != null)
            {
                if (step.RequiresDocument)
                {
                    var hasDocument = checkIn.Documents.Any(d => d.Status != DocumentStatus.Rejected);

                    if (model.Document != null)
                    {
                        var fileError = _fileService.ValidateDocument(model.Document);
                        if (fileError != null)
                        {
                            ModelState.AddModelError(nameof(model.Document), fileError);
                            return View(view);
                        }

                        // Replace any earlier upload for this step
                        foreach (var old in checkIn.Documents.Where(d => d.Status != DocumentStatus.Verified).ToList())
                        {
                            _context.GuestDocuments.Remove(old);
                        }

                        var storedName = await _fileService.SaveGuestDocumentAsync(model.Document);

                        checkIn.Documents.Add(new GuestDocument
                        {
                            DocumentType = string.IsNullOrWhiteSpace(model.DocumentType)
                                ? step.DocumentType ?? "ID or Passport"
                                : model.DocumentType,
                            FileName = storedName,
                            OriginalFileName = Path.GetFileName(model.Document.FileName),
                            Status = DocumentStatus.Pending,
                            UploadedAt = DateTime.UtcNow
                        });
                    }
                    else if (!hasDocument)
                    {
                        ModelState.AddModelError(nameof(model.Document), "Please upload your ID or passport to continue.");
                        return View(view);
                    }
                }
                else if (!model.Accepted)
                {
                    ModelState.AddModelError(nameof(model.Accepted), "Please confirm you have read this step.");
                    return View(view);
                }
            }

            checkIn.Status = CheckInStatus.InProgress;

            // Last step: hand everything to the host for verification
            if (checkIn.CurrentStep >= steps.Count)
            {
                checkIn.Status = CheckInStatus.Submitted;
                checkIn.SubmittedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                await _activityLog.LogAsync(CurrentUserId, "CheckInSubmitted", ActivityType.CheckIn,
                    $"Booking #{booking.Id}");

                await _notifications.CreateAsync(booking.Property!.HostId, "Check-in Ready for Verification",
                    $"A guest completed check-in for '{booking.Property.Title}'. Please verify their documents.",
                    NotificationType.CheckIn, "/Host/GuestDocuments");

                TempData["Success"] = "Check-in submitted! The host will verify your documents.";
                return RedirectToAction(nameof(CheckIn), new { id = booking.Id });
            }

            checkIn.CurrentStep++;
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(CheckIn), new { id = booking.Id });
        }

        // Review (after the stay has started)

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Review(int bookingId, int rating, string? comment)
        {
            var booking = await GetOwnBookingAsync(bookingId);
            if (booking == null)
            {
                return NotFound();
            }

            if (booking.Status != BookingStatus.CheckedIn && booking.Status != BookingStatus.Completed)
            {
                TempData["Error"] = "You can review a stay once you have checked in.";
                return RedirectToAction(nameof(Details), new { id = bookingId });
            }

            if (rating < 1 || rating > 5)
            {
                TempData["Error"] = "Please choose a rating from 1 to 5 stars.";
                return RedirectToAction(nameof(Details), new { id = bookingId });
            }

            var alreadyReviewed = await _context.Reviews
                .AnyAsync(r => r.PropertyId == booking.PropertyId && r.ReviewerId == CurrentUserId);

            if (alreadyReviewed)
            {
                TempData["Error"] = "You have already reviewed this property.";
                return RedirectToAction(nameof(Details), new { id = bookingId });
            }

            _context.Reviews.Add(new Review
            {
                PropertyId = booking.PropertyId,
                ReviewerId = CurrentUserId,
                Rating = rating,
                Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(),
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();

            await _notifications.CreateAsync(booking.Property!.HostId, "New Review",
                $"'{booking.Property.Title}' received a {rating}-star review.",
                NotificationType.General, "/Host/Dashboard");

            TempData["Success"] = "Thanks for your review!";
            return RedirectToAction(nameof(Details), new { id = bookingId });
        }

        // Shared helper: does this property already have a confirmed stay overlapping these dates?
        // Also used by HostController when approving a booking.
        public static async Task<bool> HasOverlapAsync(ApplicationDbContext context, int propertyId,
            DateTime checkIn, DateTime checkOut, int? excludeBookingId = null)
        {
            return await context.Bookings.AnyAsync(b =>
                b.PropertyId == propertyId &&
                b.Id != (excludeBookingId ?? 0) &&
                (b.Status == BookingStatus.Approved || b.Status == BookingStatus.CheckedIn) &&
                b.CheckInDate < checkOut &&
                checkIn < b.CheckOutDate);
        }

        // Private helpers

        private async Task<Booking?> GetOwnBookingAsync(int id)
        {
            return await _context.Bookings
                .Include(b => b.Property)
                    .ThenInclude(p => p!.Images)
                .Include(b => b.Property)
                    .ThenInclude(p => p!.Host)
                .Include(b => b.Payment)
                .Include(b => b.GuestCheckIn)
                    .ThenInclude(g => g!.Documents)
                .FirstOrDefaultAsync(b => b.Id == id && b.GuestId == CurrentUserId);
        }

        private async Task<string?> ValidateRequestAsync(HostProperty property, BookingRequestViewModel request)
        {
            if (property.HostId == CurrentUserId)
            {
                return "You can't book your own property.";
            }

            if (request.CheckInDate.Date < DateTime.Today)
            {
                return "Check-in can't be in the past.";
            }

            if (request.CheckOutDate.Date <= request.CheckInDate.Date)
            {
                return "Checkout must be at least one night after check-in.";
            }

            if (request.NumberOfGuests < 1 || request.NumberOfGuests > property.MaxGuests)
            {
                return $"This place allows up to {property.MaxGuests} guests.";
            }

            if (await HasOverlapAsync(_context, property.Id, request.CheckInDate.Date, request.CheckOutDate.Date))
            {
                return "Those dates are already booked. Please choose different dates.";
            }

            return null;
        }

        private static BookingSummaryViewModel BuildSummary(HostProperty property, BookingRequestViewModel request)
        {
            var nights = Booking.CalculateNights(request.CheckInDate, request.CheckOutDate);
            var serviceFee = Booking.CalculateServiceFee(property.PricePerNight, nights);

            return new BookingSummaryViewModel
            {
                Property = property,
                Request = request,
                Nights = nights,
                Subtotal = property.PricePerNight * nights,
                CleaningFee = property.CleaningFee,
                ServiceFee = serviceFee,
                TotalPrice = Booking.CalculateTotal(property.PricePerNight, nights, property.CleaningFee, serviceFee)
            };
        }

        private static string? PaymentError(Booking booking)
        {
            if (booking.Payment?.Status == PaymentStatus.Paid)
            {
                return "This booking has already been paid.";
            }

            if (booking.Status != BookingStatus.Approved)
            {
                return "You can pay once the host has approved your booking.";
            }

            return null;
        }

        private static string? CheckInError(Booking booking)
        {
            if (booking.Status != BookingStatus.Approved && booking.Status != BookingStatus.CheckedIn)
            {
                return "Check-in opens once your booking is approved.";
            }

            if (booking.Payment?.Status != PaymentStatus.Paid)
            {
                return "Please complete payment before checking in.";
            }

            return null;
        }

        private async Task<GuestCheckIn> GetOrCreateCheckInAsync(Booking booking)
        {
            var checkIn = await _context.GuestCheckIns
                .Include(g => g.CheckInProcess)
                .Include(g => g.Documents)
                .FirstOrDefaultAsync(g => g.BookingId == booking.Id);

            if (checkIn != null)
            {
                return checkIn;
            }

            // Use the host's process, or create the default one if the host never set it up
            var process = await _context.CheckInProcesses
                .FirstOrDefaultAsync(c => c.PropertyId == booking.PropertyId);

            if (process == null)
            {
                process = new CheckInProcess
                {
                    PropertyId = booking.PropertyId,
                    Title = $"Check-in for {booking.Property!.Title}"
                };
                process.SetSteps(CheckInProcess.DefaultSteps());
                _context.CheckInProcesses.Add(process);
            }

            checkIn = new GuestCheckIn
            {
                BookingId = booking.Id,
                CheckInProcess = process,
                Status = CheckInStatus.NotStarted,
                CurrentStep = 1,
                CreatedAt = DateTime.UtcNow
            };

            _context.GuestCheckIns.Add(checkIn);
            await _context.SaveChangesAsync();

            return checkIn;
        }

        private static CheckInViewModel BuildCheckInModel(Booking booking, GuestCheckIn checkIn)
        {
            var steps = checkIn.CheckInProcess!.GetSteps();

            return new CheckInViewModel
            {
                BookingId = booking.Id,
                Booking = booking,
                GuestCheckIn = checkIn,
                Steps = steps,
                CurrentStep = Math.Clamp(checkIn.CurrentStep, 1, Math.Max(1, steps.Count))
            };
        }
    }
}