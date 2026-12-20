using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using StayBnb.Models;

namespace StayBnb.Data
{
    // IdentityDbContext<ApplicationUser> keeps the string primary key on users (matches the ERD)
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        // Users are already available through the inherited "Users" DbSet
        public DbSet<HostProperty> HostProperties { get; set; }
        public DbSet<PropertyImage> PropertyImages { get; set; }
        public DbSet<Amenity> Amenities { get; set; }
        public DbSet<PropertyAmenity> PropertyAmenities { get; set; }
        public DbSet<Booking> Bookings { get; set; }
        public DbSet<Payment> Payments { get; set; }
        public DbSet<Review> Reviews { get; set; }
        public DbSet<WishlistItem> WishlistItems { get; set; }
        public DbSet<HostApplication> HostApplications { get; set; }
        public DbSet<CheckInProcess> CheckInProcesses { get; set; }
        public DbSet<GuestCheckIn> GuestCheckIns { get; set; }
        public DbSet<GuestDocument> GuestDocuments { get; set; }
        public DbSet<Message> Messages { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<ActivityLog> ActivityLogs { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // A note on delete rules:
            // SQL Server refuses a table that can be reached by more than one cascade-delete path
            // (e.g. User -> Booking and User -> HostProperty -> Booking). Every relationship that
            // starts at a user therefore uses Restrict, and cascades only run "downwards"
            // inside one aggregate (Property -> Images, Booking -> Payment, CheckIn -> Documents).

            // HostProperty
            modelBuilder.Entity<HostProperty>(e =>
            {
                // One-to-Many: ApplicationUser -> HostProperty
                e.HasOne(p => p.Host)
                 .WithMany(u => u.Properties)
                 .HasForeignKey(p => p.HostId)
                 .OnDelete(DeleteBehavior.Restrict);

                // Speeds up the gallery filters
                e.HasIndex(p => p.City);
                e.HasIndex(p => p.IsActive);
            });

            // PropertyImage
            // One-to-Many: HostProperty -> PropertyImage
            modelBuilder.Entity<PropertyImage>()
                .HasOne(i => i.Property)
                .WithMany(p => p.Images)
                .HasForeignKey(i => i.PropertyId)
                .OnDelete(DeleteBehavior.Cascade);

            // Amenity (Many-to-Many through PropertyAmenity)
            modelBuilder.Entity<PropertyAmenity>(e =>
            {
                e.HasKey(pa => new { pa.PropertyId, pa.AmenityId });

                e.HasOne(pa => pa.Property)
                 .WithMany(p => p.PropertyAmenities)
                 .HasForeignKey(pa => pa.PropertyId)
                 .OnDelete(DeleteBehavior.Cascade);

                e.HasOne(pa => pa.Amenity)
                 .WithMany(a => a.PropertyAmenities)
                 .HasForeignKey(pa => pa.AmenityId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Amenity>()
                .HasIndex(a => a.Name)
                .IsUnique();

            // Booking
            modelBuilder.Entity<Booking>(e =>
            {
                // One-to-Many: HostProperty -> Booking (keep booking history if someone tries to delete a property)
                e.HasOne(b => b.Property)
                 .WithMany(p => p.Bookings)
                 .HasForeignKey(b => b.PropertyId)
                 .OnDelete(DeleteBehavior.Restrict);

                // One-to-Many: ApplicationUser -> Booking
                e.HasOne(b => b.Guest)
                 .WithMany(u => u.Bookings)
                 .HasForeignKey(b => b.GuestId)
                 .OnDelete(DeleteBehavior.Restrict);

                e.HasIndex(b => b.Status);
            });

            // Payment
            // One-to-One: Booking -> Payment (unique index on BookingId enforces "one")
            modelBuilder.Entity<Payment>(e =>
            {
                e.HasOne(p => p.Booking)
                 .WithOne(b => b.Payment)
                 .HasForeignKey<Payment>(p => p.BookingId)
                 .OnDelete(DeleteBehavior.Cascade);

                e.HasIndex(p => p.BookingId).IsUnique();
            });

            // Review
            modelBuilder.Entity<Review>(e =>
            {
                // One-to-Many: HostProperty -> Review
                e.HasOne(r => r.Property)
                 .WithMany(p => p.Reviews)
                 .HasForeignKey(r => r.PropertyId)
                 .OnDelete(DeleteBehavior.Cascade);

                // One-to-Many: ApplicationUser -> Review
                e.HasOne(r => r.Reviewer)
                 .WithMany(u => u.Reviews)
                 .HasForeignKey(r => r.ReviewerId)
                 .OnDelete(DeleteBehavior.Restrict);

                // Rating int (1-5), enforced in the database too
                e.ToTable(t => t.HasCheckConstraint("CK_Review_Rating", "[Rating] BETWEEN 1 AND 5"));
            });

            // WishlistItem
            modelBuilder.Entity<WishlistItem>(e =>
            {
                e.HasOne(w => w.User)
                 .WithMany(u => u.WishlistItems)
                 .HasForeignKey(w => w.UserId)
                 .OnDelete(DeleteBehavior.Cascade);

                e.HasOne(w => w.Property)
                 .WithMany()
                 .HasForeignKey(w => w.PropertyId)
                 .OnDelete(DeleteBehavior.Cascade);

                // A user can only save the same property once
                e.HasIndex(w => new { w.UserId, w.PropertyId }).IsUnique();
            });

            // HostApplication
            modelBuilder.Entity<HostApplication>(e =>
            {
                e.HasOne(a => a.ApplicationUser)
                 .WithMany(u => u.HostApplications)
                 .HasForeignKey(a => a.ApplicationUserId)
                 .OnDelete(DeleteBehavior.Restrict);

                // The admin who reviewed it (second link to the users table)
                e.HasOne(a => a.ReviewedBy)
                 .WithMany()
                 .HasForeignKey(a => a.ReviewedById)
                 .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(a => a.Property)
                 .WithMany(p => p.HostApplications)
                 .HasForeignKey(a => a.PropertyId)
                 .OnDelete(DeleteBehavior.Cascade);

                e.HasIndex(a => a.Status);
            });

            // CheckInProcess
            // One-to-One: HostProperty -> CheckInProcess
            modelBuilder.Entity<CheckInProcess>(e =>
            {
                e.HasOne(c => c.Property)
                 .WithOne(p => p.CheckInProcess)
                 .HasForeignKey<CheckInProcess>(c => c.PropertyId)
                 .OnDelete(DeleteBehavior.Cascade);

                e.HasIndex(c => c.PropertyId).IsUnique();
            });

            // GuestCheckIn
            modelBuilder.Entity<GuestCheckIn>(e =>
            {
                // One-to-One: Booking -> GuestCheckIn
                e.HasOne(g => g.Booking)
                 .WithOne(b => b.GuestCheckIn)
                 .HasForeignKey<GuestCheckIn>(g => g.BookingId)
                 .OnDelete(DeleteBehavior.Cascade);

                e.HasIndex(g => g.BookingId).IsUnique();

                e.HasOne(g => g.CheckInProcess)
                 .WithMany(c => c.GuestCheckIns)
                 .HasForeignKey(g => g.CheckInProcessId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // GuestDocument
            // One-to-Many: GuestCheckIn -> GuestDocument
            modelBuilder.Entity<GuestDocument>()
                .HasOne(d => d.GuestCheckIn)
                .WithMany(g => g.Documents)
                .HasForeignKey(d => d.GuestCheckInId)
                .OnDelete(DeleteBehavior.Cascade);

            // Message
            // Two links to the users table, so both must be Restrict
            modelBuilder.Entity<Message>(e =>
            {
                e.HasOne(m => m.Sender)
                 .WithMany(u => u.SentMessages)
                 .HasForeignKey(m => m.SenderId)
                 .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(m => m.Receiver)
                 .WithMany(u => u.ReceivedMessages)
                 .HasForeignKey(m => m.ReceiverId)
                 .OnDelete(DeleteBehavior.Restrict);

                // Fast unread count for the inbox badge
                e.HasIndex(m => new { m.ReceiverId, m.IsRead });
            });

            // Notification
            modelBuilder.Entity<Notification>(e =>
            {
                e.HasOne(n => n.User)
                 .WithMany(u => u.Notifications)
                 .HasForeignKey(n => n.UserId)
                 .OnDelete(DeleteBehavior.Cascade);

                // Fast unread count for the bell icon
                e.HasIndex(n => new { n.UserId, n.IsRead });
            });

            // ActivityLog
            modelBuilder.Entity<ActivityLog>(e =>
            {
                // UserId is nullable: keep the log entry if the user is deleted
                e.HasOne(l => l.User)
                 .WithMany(u => u.ActivityLogs)
                 .HasForeignKey(l => l.UserId)
                 .OnDelete(DeleteBehavior.SetNull);

                e.HasIndex(l => l.CreatedAt);
            });
        }
    }
}