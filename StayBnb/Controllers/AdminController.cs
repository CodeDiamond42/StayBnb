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
    // Admin Dashboard: /Admin/Dashboard, /Admin/HostRequests, /Admin/Users, /Admin/ActivityLogs
    [Authorize(Roles = RoleSeeder.Admin + "," + RoleSeeder.SuperAdmin)]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly HostApplicationService _hostApplications;
        private readonly ActivityLogService _activityLog;
        private readonly NotificationService _notifications;

        public AdminController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            HostApplicationService hostApplications,
            ActivityLogService activityLog,
            NotificationService notifications)
        {
            _context = context;
            _userManager = userManager;
            _hostApplications = hostApplications;
            _activityLog = activityLog;
            _notifications = notifications;
        }

        private string CurrentUserId => _userManager.GetUserId(User)!;

        // Dashboard Overview

        public async Task<IActionResult> Dashboard()
        {
            var hosts = await _userManager.GetUsersInRoleAsync(RoleSeeder.Host);

            var model = new AdminDashboardViewModel
            {
                TotalUsers = await _context.Users.CountAsync(),
                PendingHostApplications = await _context.HostApplications.CountAsync(a => a.Status == ApplicationStatus.Pending),
                ActiveProperties = await _context.HostProperties.CountAsync(p => p.IsActive),
                PlatformRevenue = await _context.Payments
                    .Where(p => p.Status == PaymentStatus.Paid)
                    .SumAsync(p => (decimal?)p.Amount) ?? 0,
                TotalBookings = await _context.Bookings.CountAsync(),
                PendingBookings = await _context.Bookings.CountAsync(b => b.Status == BookingStatus.Pending),
                ApprovedHosts = hosts.Count,
                RecentActivity = await _activityLog.GetRecentAsync(8),
                RecentApplications = await _context.HostApplications
                    .Include(a => a.ApplicationUser)
                    .Include(a => a.Property)
                    .OrderByDescending(a => a.AppliedAt)
                    .Take(5)
                    .ToListAsync(),
                RecentBookings = await _context.Bookings
                    .Include(b => b.Guest)
                    .Include(b => b.Property)
                    .Include(b => b.Payment)
                    .OrderByDescending(b => b.CreatedAt)
                    .Take(5)
                    .ToListAsync()
            };

            return View(model);
        }

        // Host Requests (list, and /Admin/HostRequests/5 opens one application)

        public async Task<IActionResult> HostRequests(int? id, ApplicationStatus? status)
        {
            if (id.HasValue)
            {
                var application = await _hostApplications.GetDetailsAsync(id.Value);
                return application == null ? NotFound() : View("HostRequestDetails", application);
            }

            var model = new HostRequestsViewModel
            {
                Status = status,
                Applications = await _hostApplications.GetAllAsync(status)
            };

            return View(model);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveApplication(int id)
        {
            var approved = await _hostApplications.ApproveAsync(id, CurrentUserId);

            TempData[approved ? "Success" : "Error"] = approved
                ? "Application approved. The user is now a Host and the property is live."
                : "This application could not be approved (it may already have been reviewed).";

            return RedirectToAction(nameof(HostRequests), new { id });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectApplication(int id, string? reason)
        {
            var rejected = await _hostApplications.RejectAsync(id, CurrentUserId, reason?.Trim());

            TempData[rejected ? "Success" : "Error"] = rejected
                ? "Application rejected."
                : "This application could not be rejected (it may already have been reviewed).";

            return RedirectToAction(nameof(HostRequests), new { id });
        }

        // User Management (SuperAdmin only)

        [Authorize(Roles = RoleSeeder.SuperAdmin)]
        public async Task<IActionResult> Users(string? search, string? role)
        {
            var query = _context.Users.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();
                query = query.Where(u =>
                    u.Email!.Contains(search) ||
                    u.FirstName.Contains(search) ||
                    u.LastName.Contains(search));
            }

            var users = await query.OrderBy(u => u.FirstName).ThenBy(u => u.LastName).ToListAsync();

            var model = new UserManagementViewModel { Search = search, RoleFilter = role };

            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);

                if (string.IsNullOrWhiteSpace(role) || roles.Contains(role))
                {
                    model.Users.Add(new UserRow { User = user, Roles = roles });
                }
            }

            return View(model);
        }

        // Only existing Guests can be promoted to Admin
        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = RoleSeeder.SuperAdmin)]
        public async Task<IActionResult> PromoteToAdmin(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            if (!await _userManager.IsInRoleAsync(user, RoleSeeder.Guest))
            {
                TempData["Error"] = "Only Guests can be promoted to Admin.";
                return RedirectToAction(nameof(Users));
            }

            await _userManager.RemoveFromRoleAsync(user, RoleSeeder.Guest);
            await _userManager.AddToRoleAsync(user, RoleSeeder.Admin);

            // Their new role applies on their next request
            await _userManager.UpdateSecurityStampAsync(user);

            await _activityLog.LogAsync(CurrentUserId, "RoleChanged", ActivityType.RoleChange,
                $"{user.Email}: Guest -> Admin");

            await _notifications.CreateAsync(user.Id, "You are now an Admin",
                "You have been given Admin access to Staybnb. Please log in again to open the Admin Dashboard.",
                NotificationType.Success, "/Admin/Dashboard");

            TempData["Success"] = $"{user.FullName} is now an Admin.";
            return RedirectToAction(nameof(Users));
        }

        // Undo a promotion (Admin -> Guest)
        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = RoleSeeder.SuperAdmin)]
        public async Task<IActionResult> RemoveAdmin(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            if (user.Id == CurrentUserId || await _userManager.IsInRoleAsync(user, RoleSeeder.SuperAdmin))
            {
                TempData["Error"] = "The SuperAdmin account can't be changed.";
                return RedirectToAction(nameof(Users));
            }

            if (!await _userManager.IsInRoleAsync(user, RoleSeeder.Admin))
            {
                TempData["Error"] = "This user is not an Admin.";
                return RedirectToAction(nameof(Users));
            }

            await _userManager.RemoveFromRoleAsync(user, RoleSeeder.Admin);
            await _userManager.AddToRoleAsync(user, RoleSeeder.Guest);
            await _userManager.UpdateSecurityStampAsync(user);

            await _activityLog.LogAsync(CurrentUserId, "RoleChanged", ActivityType.RoleChange,
                $"{user.Email}: Admin -> Guest");

            TempData["Success"] = $"{user.FullName} is no longer an Admin.";
            return RedirectToAction(nameof(Users));
        }

        // Activity Logs (system audit)

        public async Task<IActionResult> ActivityLogs(ActivityType? type, string? search)
        {
            var model = new ActivityLogsViewModel
            {
                Type = type,
                Search = search,
                Logs = await _activityLog.GetLogsAsync(type, search)
            };

            return View(model);
        }
    }
}