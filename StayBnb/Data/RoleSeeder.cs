using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StayBnb.Models;

namespace StayBnb.Data
{
    // Runs on startup: applies migrations, creates the roles, the SuperAdmin account and the amenities
    public static class RoleSeeder
    {
        public const string Guest = "Guest";
        public const string Host = "Host";
        public const string Admin = "Admin";
        public const string SuperAdmin = "SuperAdmin";

        public static async Task SeedAsync(IServiceProvider services)
        {
            var context = services.GetRequiredService<ApplicationDbContext>();
            var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            var configuration = services.GetRequiredService<IConfiguration>();
            var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("RoleSeeder");

            // Creates or updates the database, so the app also runs on a fresh machine
            await context.Database.MigrateAsync();

            await SeedRolesAsync(roleManager);
            await SeedSuperAdminAsync(userManager, configuration, logger);
            await SeedAmenitiesAsync(context);
        }

        // Roles

        private static async Task SeedRolesAsync(RoleManager<IdentityRole> roleManager)
        {
            string[] roles = { Guest, Host, Admin, SuperAdmin };

            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }
        }

        // SuperAdmin (the only user who can promote Guests to Admin)

        private static async Task SeedSuperAdminAsync(UserManager<ApplicationUser> userManager,
            IConfiguration configuration, ILogger logger)
        {
            // Can be overridden in appsettings.json under "SuperAdmin"
            var email = configuration["SuperAdmin:Email"] ?? "superadmin@staybnb.com";
            var password = configuration["SuperAdmin:Password"] ?? "SuperAdmin@123";

            var superAdmin = await userManager.FindByEmailAsync(email);

            if (superAdmin == null)
            {
                superAdmin = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    FirstName = "Super",
                    LastName = "Admin",
                    CreatedAt = DateTime.UtcNow
                };

                var result = await userManager.CreateAsync(superAdmin, password);

                if (!result.Succeeded)
                {
                    logger.LogError("Could not create the SuperAdmin: {Errors}",
                        string.Join(", ", result.Errors.Select(e => e.Description)));
                    return;
                }
            }

            if (!await userManager.IsInRoleAsync(superAdmin, SuperAdmin))
            {
                await userManager.AddToRoleAsync(superAdmin, SuperAdmin);
            }
        }

        // Amenities (icons are Bootstrap Icons classes)

        private static async Task SeedAmenitiesAsync(ApplicationDbContext context)
        {
            if (await context.Amenities.AnyAsync())
            {
                return;
            }

            context.Amenities.AddRange(
                new Amenity { Name = "Wifi", IconClass = "bi-wifi" },
                new Amenity { Name = "Kitchen", IconClass = "bi-cup-hot" },
                new Amenity { Name = "Washer", IconClass = "bi-droplet" },
                new Amenity { Name = "Dryer", IconClass = "bi-wind" },
                new Amenity { Name = "Air Conditioning", IconClass = "bi-snow" },
                new Amenity { Name = "Heating", IconClass = "bi-thermometer-sun" },
                new Amenity { Name = "Free Parking", IconClass = "bi-p-circle" },
                new Amenity { Name = "Pool", IconClass = "bi-water" },
                new Amenity { Name = "TV", IconClass = "bi-tv" },
                new Amenity { Name = "Workspace", IconClass = "bi-laptop" },
                new Amenity { Name = "Braai Area", IconClass = "bi-fire" },
                new Amenity { Name = "Security", IconClass = "bi-shield-check" }
            );

            await context.SaveChangesAsync();
        }
    }
}