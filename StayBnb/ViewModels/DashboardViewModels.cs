using StayBnb.Models;

namespace StayBnb.ViewModels
{
    // Host Dashboard (earnings are shown here too)
    public class HostDashboardViewModel
    {
        public string HostName { get; set; } = string.Empty;

        public int TotalProperties { get; set; }
        public int ActiveProperties { get; set; }

        public int TotalBookings { get; set; }
        public int BookingsThisMonth { get; set; }
        public int PendingRequests { get; set; }

        public decimal TotalEarnings { get; set; }
        public decimal EarningsThisMonth { get; set; }

        public double AverageRating { get; set; }
        public int ReviewCount { get; set; }

        public int CheckInsToVerify { get; set; }

        public List<Booking> RecentBookings { get; set; } = new();
        public List<Booking> UpcomingStays { get; set; } = new();
        public List<Review> RecentReviews { get; set; } = new();

        // Last 6 months, oldest first: ("Jan 2026", 4200.00)
        public List<(string Month, decimal Amount)> MonthlyEarnings { get; set; } = new();
    }

    // Admin Dashboard Overview
    public class AdminDashboardViewModel
    {
        public int TotalUsers { get; set; }
        public int PendingHostApplications { get; set; }
        public int ActiveProperties { get; set; }
        public decimal PlatformRevenue { get; set; }
        public int TotalBookings { get; set; }
        public int PendingBookings { get; set; }
        public int ApprovedHosts { get; set; }

        public List<ActivityLog> RecentActivity { get; set; } = new();
        public List<HostApplication> RecentApplications { get; set; } = new();
        public List<Booking> RecentBookings { get; set; } = new();
    }

    // SuperAdmin: find Guests and promote them to Admin
    public class UserManagementViewModel
    {
        public string? Search { get; set; }
        public string? RoleFilter { get; set; }
        public List<UserRow> Users { get; set; } = new();
    }

    public class UserRow
    {
        public ApplicationUser User { get; set; } = null!;
        public IList<string> Roles { get; set; } = new List<string>();

        public string RolesDisplay => Roles.Count == 0 ? "None" : string.Join(", ", Roles);
        public bool IsGuest => Roles.Contains("Guest");
        public bool IsAdmin => Roles.Contains("Admin");
        public bool IsSuperAdmin => Roles.Contains("SuperAdmin");
    }

    // Admin: Activity Logs page
    public class ActivityLogsViewModel
    {
        public ActivityType? Type { get; set; }
        public string? Search { get; set; }
        public List<ActivityLog> Logs { get; set; } = new();
    }

    // Admin: Host Requests page
    public class HostRequestsViewModel
    {
        public ApplicationStatus? Status { get; set; }
        public List<HostApplication> Applications { get; set; } = new();
    }
}