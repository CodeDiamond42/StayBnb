using Microsoft.EntityFrameworkCore;
using StayBnb.Data;
using StayBnb.Models;

namespace StayBnb.Services
{
    // Records logins, role changes, booking status updates and other important events
    public class ActivityLogService
    {
        private readonly ApplicationDbContext _context;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public ActivityLogService(ApplicationDbContext context, IHttpContextAccessor httpContextAccessor)
        {
            _context = context;
            _httpContextAccessor = httpContextAccessor;
        }

        public async Task LogAsync(string? userId, string action, ActivityType activityType, string? details = null)
        {
            var log = new ActivityLog
            {
                UserId = userId,
                Action = action,
                ActivityType = activityType,
                Details = details,
                IpAddress = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString(),
                CreatedAt = DateTime.UtcNow
            };

            _context.ActivityLogs.Add(log);
            await _context.SaveChangesAsync();
        }

        // Used by the admin dashboard's "Recent Activity" table
        public async Task<List<ActivityLog>> GetRecentAsync(int count = 10)
        {
            return await _context.ActivityLogs
                .Include(l => l.User)
                .OrderByDescending(l => l.CreatedAt)
                .Take(count)
                .ToListAsync();
        }

        // Used by the Activity Logs page, with optional filters
        public async Task<List<ActivityLog>> GetLogsAsync(ActivityType? type = null, string? search = null, int take = 200)
        {
            var query = _context.ActivityLogs
                .Include(l => l.User)
                .AsQueryable();

            if (type.HasValue)
            {
                query = query.Where(l => l.ActivityType == type.Value);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(l =>
                    l.Action.Contains(search) ||
                    (l.Details != null && l.Details.Contains(search)) ||
                    (l.User != null && (l.User.Email!.Contains(search) ||
                                        l.User.FirstName.Contains(search) ||
                                        l.User.LastName.Contains(search))));
            }

            return await query
                .OrderByDescending(l => l.CreatedAt)
                .Take(take)
                .ToListAsync();
        }
    }
}