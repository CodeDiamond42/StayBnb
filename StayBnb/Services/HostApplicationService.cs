using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StayBnb.Data;
using StayBnb.Models;

namespace StayBnb.Services
{
    // Handles the whole host application lifecycle: submit, approve (Guest -> Host role swap) and reject
    public class HostApplicationService
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly FileService _fileService;
        private readonly ActivityLogService _activityLog;
        private readonly NotificationService _notifications;

        public HostApplicationService(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            FileService fileService,
            ActivityLogService activityLog,
            NotificationService notifications)
        {
            _context = context;
            _userManager = userManager;
            _fileService = fileService;
            _activityLog = activityLog;
            _notifications = notifications;
        }

        // Submit

        /// <summary>
        /// Saves the property, its images and amenities, and creates a pending HostApplication.
        /// Throws InvalidOperationException if there is no valid image (an application is incomplete without one).
        /// </summary>
        public async Task<HostApplication> SubmitAsync(string userId, HostProperty property,
            List<IFormFile>? images, List<int>? amenityIds)
        {
            // Rule from the brief: an application cannot be submitted without at least one image
            if (images == null || images.Count == 0)
            {
                throw new InvalidOperationException("Please upload at least one photo of your property.");
            }

            foreach (var image in images)
            {
                var error = _fileService.ValidateImage(image);
                if (error != null)
                {
                    throw new InvalidOperationException(error);
                }
            }

            var user = await _userManager.FindByIdAsync(userId)
                ?? throw new InvalidOperationException("User not found.");

            // An existing Host listing another property is an "additional" application
            var isAdditional = await _userManager.IsInRoleAsync(user, "Host");

            // Guests may only have one pending application at a time
            if (!isAdditional && await HasPendingApplicationAsync(userId))
            {
                throw new InvalidOperationException("You already have an application waiting for review.");
            }

            var savedImageUrls = new List<string>();

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // The property stays hidden until an admin approves it
                property.HostId = userId;
                property.IsActive = false;
                property.CreatedAt = DateTime.UtcNow;

                for (int i = 0; i < images.Count; i++)
                {
                    var url = await _fileService.SavePropertyImageAsync(images[i]);
                    savedImageUrls.Add(url);
                    property.Images.Add(new PropertyImage { ImageUrl = url, IsCover = i == 0 });
                }

                if (amenityIds != null)
                {
                    foreach (var amenityId in amenityIds.Distinct())
                    {
                        property.PropertyAmenities.Add(new PropertyAmenity { AmenityId = amenityId });
                    }
                }

                var application = new HostApplication
                {
                    ApplicationUserId = userId,
                    Property = property,
                    Status = ApplicationStatus.Pending,
                    AppliedAt = DateTime.UtcNow,
                    IsAdditionalProperty = isAdditional
                };

                _context.HostApplications.Add(application);
                await _context.SaveChangesAsync();

                var action = isAdditional ? "AdditionalPropertyApplicationSubmitted" : "HostApplicationSubmitted";
                await _activityLog.LogAsync(userId, action, ActivityType.HostApplication,
                    $"Application #{application.Id} for '{property.Title}'");

                await _notifications.CreateAsync(userId,
                    isAdditional ? "Additional Property Application Submitted" : "Host Application Submitted",
                    $"Your application for '{property.Title}' has been received and is under review.",
                    isAdditional ? NotificationType.AdditionalPropertyApplication : NotificationType.HostApplication,
                    isAdditional ? "/Host/Properties" : "/HostApplication/Status");

                await _notifications.NotifyAdminsAsync("New Host Application",
                    $"{user.FullName} submitted '{property.Title}' for review.",
                    NotificationType.HostApplication,
                    $"/Admin/HostRequests/{application.Id}");

                await transaction.CommitAsync();
                return application;
            }
            catch
            {
                await transaction.RollbackAsync();

                // Don't leave orphaned image files behind if the database save failed
                foreach (var url in savedImageUrls)
                {
                    _fileService.DeletePropertyImage(url);
                }

                throw;
            }
        }

        // Approve

        /// <summary>
        /// Approves the application, activates the property and swaps the user's role from Guest to Host.
        /// Returns false if the application doesn't exist or was already reviewed.
        /// </summary>
        public async Task<bool> ApproveAsync(int applicationId, string adminId)
        {
            var application = await _context.HostApplications
                .Include(a => a.Property)
                    .ThenInclude(p => p!.CheckInProcess)
                .Include(a => a.ApplicationUser)
                .FirstOrDefaultAsync(a => a.Id == applicationId);

            if (application == null || application.Status != ApplicationStatus.Pending
                || application.ApplicationUser == null || application.Property == null)
            {
                return false;
            }

            var user = application.ApplicationUser;
            var property = application.Property;

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                application.Status = ApplicationStatus.Approved;
                application.ReviewedById = adminId;
                application.ReviewedAt = DateTime.UtcNow;

                property.IsActive = true;

                // Give every approved property a default check-in process the host can edit later
                if (property.CheckInProcess == null)
                {
                    var checkIn = new CheckInProcess { Title = $"Check-in for {property.Title}" };
                    checkIn.SetSteps(CheckInProcess.DefaultSteps());
                    property.CheckInProcess = checkIn;
                }

                await _context.SaveChangesAsync();

                // The role swap: add Host, remove Guest (a user is either a Guest or a Host, never both)
                var roleChanged = false;

                if (!await _userManager.IsInRoleAsync(user, "Host"))
                {
                    var addResult = await _userManager.AddToRoleAsync(user, "Host");
                    if (!addResult.Succeeded)
                    {
                        throw new InvalidOperationException("Could not add the Host role.");
                    }
                    roleChanged = true;
                }

                if (await _userManager.IsInRoleAsync(user, "Guest"))
                {
                    var removeResult = await _userManager.RemoveFromRoleAsync(user, "Guest");
                    if (!removeResult.Succeeded)
                    {
                        throw new InvalidOperationException("Could not remove the Guest role.");
                    }
                    roleChanged = true;
                }

                if (roleChanged)
                {
                    // Invalidates the user's current login cookie so their new role takes effect
                    await _userManager.UpdateSecurityStampAsync(user);

                    await _activityLog.LogAsync(adminId, "RoleChanged", ActivityType.RoleChange,
                        $"{user.Email}: Guest -> Host");
                }

                await _activityLog.LogAsync(adminId, "HostApplicationApproved", ActivityType.HostApplication,
                    $"Application #{application.Id} for '{property.Title}'");

                await _notifications.CreateAsync(user.Id, "Host Application Approved",
                    roleChanged
                        ? $"Congratulations! Your host application for '{property.Title}' has been approved. Please log in again to open your Host Dashboard."
                        : $"Your property '{property.Title}' has been approved and is now live.",
                    NotificationType.Success,
                    "/Host/Dashboard");

                await transaction.CommitAsync();
                return true;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        // Reject

        public async Task<bool> RejectAsync(int applicationId, string adminId, string? reason)
        {
            var application = await _context.HostApplications
                .Include(a => a.Property)
                .FirstOrDefaultAsync(a => a.Id == applicationId);

            if (application == null || application.Status != ApplicationStatus.Pending)
            {
                return false;
            }

            application.Status = ApplicationStatus.Rejected;
            application.ReviewedById = adminId;
            application.ReviewedAt = DateTime.UtcNow;
            application.RejectionReason = reason;

            // The property stays inactive, so it never appears in the gallery
            if (application.Property != null)
            {
                application.Property.IsActive = false;
            }

            await _context.SaveChangesAsync();

            await _activityLog.LogAsync(adminId, "HostApplicationRejected", ActivityType.HostApplication,
                $"Application #{application.Id}" + (string.IsNullOrWhiteSpace(reason) ? "" : $": {reason}"));

            await _notifications.CreateAsync(application.ApplicationUserId, "Host Application Rejected",
                string.IsNullOrWhiteSpace(reason)
                    ? "Unfortunately your host application was not approved."
                    : $"Unfortunately your host application was not approved. Reason: {reason}",
                NotificationType.HostApplication,
                "/HostApplication/Status");

            return true;
        }

        // Queries

        public async Task<bool> HasPendingApplicationAsync(string userId)
        {
            return await _context.HostApplications
                .AnyAsync(a => a.ApplicationUserId == userId && a.Status == ApplicationStatus.Pending);
        }

        public async Task<List<HostApplication>> GetForUserAsync(string userId)
        {
            return await _context.HostApplications
                .Include(a => a.Property)
                    .ThenInclude(p => p!.Images)
                .Where(a => a.ApplicationUserId == userId)
                .OrderByDescending(a => a.AppliedAt)
                .ToListAsync();
        }

        public async Task<List<HostApplication>> GetAllAsync(ApplicationStatus? status = null)
        {
            var query = _context.HostApplications
                .Include(a => a.ApplicationUser)
                .Include(a => a.Property)
                    .ThenInclude(p => p!.Images)
                .AsQueryable();

            if (status.HasValue)
            {
                query = query.Where(a => a.Status == status.Value);
            }

            return await query
                .OrderByDescending(a => a.AppliedAt)
                .ToListAsync();
        }

        public async Task<HostApplication?> GetDetailsAsync(int applicationId)
        {
            return await _context.HostApplications
                .Include(a => a.ApplicationUser)
                .Include(a => a.ReviewedBy)
                .Include(a => a.Property)
                    .ThenInclude(p => p!.Images)
                .Include(a => a.Property)
                    .ThenInclude(p => p!.PropertyAmenities)
                        .ThenInclude(pa => pa.Amenity)
                .FirstOrDefaultAsync(a => a.Id == applicationId);
        }
    }
}