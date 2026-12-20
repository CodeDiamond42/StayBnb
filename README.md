# Staybnb

## About the App

Staybnb is a managed property rental platform inspired by Airbnb, built with ASP.NET Core MVC, Entity Framework Core and SQL Server. Users start as Guests who can browse and book properties, can apply to become Hosts, and are overseen by Administrators who keep the marketplace safe.

Every user has exactly one role at a time. When an Admin approves a Host application, the Guest role is swapped for the Host role. Only the SuperAdmin can promote Guests to Admin.

## Features

### Identity and Roles
- Built on ASP.NET Core Identity with an extended `ApplicationUser` (first name, last name, join date)
- A custom `AccountController` assigns the Guest role at registration and logs every login
- Routes are protected with `[Authorize(Roles = "RoleName")]`, so Hosts cannot open Guest-only pages and vice versa. Blocked requests show a custom Access Denied page and are logged
- The `RoleSeeder` applies migrations and seeds the roles, the SuperAdmin and the amenities on startup

### Guest
- Browse active properties in an Airbnb-style gallery and filter by city or property type
- Book a property by choosing dates and number of guests. The total is `(PricePerNight x Nights) + CleaningFee + ServiceFee`, where the service fee is 12% of the nightly total
- Complete a multi-step check-in for approved bookings, including uploading an ID or Passport for the Host to verify
- Save properties to a wishlist and leave reviews (1 to 5)
- Apply to become a Host with property details and at least one image. Only one application can be pending at a time

### Host
- Dashboard with total properties, bookings, earnings and rating
- Manage listings and toggle a property between active and inactive
- Add more properties through **Add New Property**, which goes through the same approval process and is marked as an additional property for the admin
- Approve or reject pending booking requests
- Edit the check-in steps for each property (new approved properties get a default three-step process)
- View the documents guests upload. Only the host who owns the property can open them

### Admin
- Dashboard with users, pending host applications, active properties, bookings and platform revenue
- Approve or reject Host and property applications. Rejection reasons are shown to the applicant on their status page
- Monitor the Activity Log

### SuperAdmin
- Everything an Admin can do, plus finding Guests and promoting them to Admin
- Promoting a Guest removes the Guest role, Hosts cannot be promoted, and removing the Admin role returns the user to Guest

### Messaging, Notifications and Logging
- Database-backed inbox to read and reply to messages (not real-time). Messages are marked as read when the receiver opens the conversation, and the sender sees a read tick
- Notification centre with read and unread statuses and a link to the related page
- The `ActivityLog` records every login, role change and booking status update

## How It Works

### Role Swap
The Guest to Host swap runs in `HostApplicationService` inside a database transaction, so a failed role change rolls back the whole approval. After a role change the user's security stamp is updated and `ValidationInterval` is set to zero in `Program.cs`, which signs the user out so they get the new role on their next login.

### Host Applications
A submitted property is saved as inactive and only goes live when an admin approves it. The image requirement is checked in both `HostApplicationController` and `HostApplicationService` so it cannot be bypassed. `FileService` only accepts jpg, jpeg, png and webp files of up to 5 MB.

### Bookings and Check-In
```
Guest requests booking -> Pending
Host approves          -> Approved
Guest checks in and uploads documents
Host verifies          -> CheckedIn
```
- `Booking.ApplyPricing` copies the nightly rate and fees onto the booking when it is created, so later price changes do not affect existing bookings
- `BookingsController` refuses past dates, too many guests, and dates that overlap an approved or checked-in stay
- Payment is simulated but still saved with a reference number such as `STB-20261020-0001`
- Guest ID documents are stored in the `App_Data` folder rather than `wwwroot`, so they are never publicly accessible

## Database

The app uses SQL Server LocalDB through Entity Framework Core, with a code-first approach and migrations. The model covers users, host applications, properties (with images and amenities), bookings and payments, reviews, wishlists, check-in processes and documents, messages, notifications and the activity log.

- Foreign keys that link back to users use `DeleteBehavior.Restrict`, so deletes only cascade down from properties and bookings
- One-to-one relationships are enforced with unique indexes in `ApplicationDbContext`
- Each property's check-in steps are stored as JSON in `CheckInProcess.StepsJson`

## Requirements

- Visual Studio 2022 with the **ASP.NET and web development** workload
- .NET SDK 8.0 or newer (included with Visual Studio)
- SQL Server LocalDB (included with Visual Studio)

## Setup and Run Instructions

### 1. Clone and Open

```
git clone https://github.com/CodeDiamond42/Staybnb.git
```

Open the `.sln` file in Visual Studio and wait for NuGet packages to restore.

### 2. Check the Connection String
In `appsettings.json`, check `DefaultConnection`. It uses LocalDB by default. For full SQL Server or SQL Server Express, change the `Server` value (for example `.\\SQLEXPRESS`).

### 3. Run
Press **F5**. The app opens in your browser, usually at `https://localhost:7244`. There is no separate database step: on startup the `RoleSeeder` in the `Data` folder applies the migrations and creates the database.

## First Run

On first startup the `RoleSeeder` creates the roles, the amenities and the SuperAdmin account. See the seeding code for the default login.

To try the full flow: register a new Guest, apply to become a Host, log in as the SuperAdmin and approve the application, then log back in as the new Host. Register a second Guest to book the property, then approve the booking as the Host and complete the check-in.

## Project Structure

- **Controllers:** `AccountController`, `HostApplicationController`, `BookingsController`, `HostController`, `MessagesController` and the rest
- **Models:** entities, `ApplicationUser` and the status enums
- **Views:** Razor views for each role
- **Data:** `ApplicationDbContext` and `RoleSeeder`
- **Services:** `HostApplicationService`, `ActivityLogService`, `NotificationService` and `FileService`
- **Migrations:** EF Core migration history
- **App_Data:** private guest documents
- **wwwroot:** CSS, JavaScript and uploaded property images

## Troubleshooting

#### The app doesn't build
Try **Build → Clean Solution**, then **Rebuild Solution**. Make sure NuGet packages restored and the correct .NET SDK is installed.

#### Cannot connect to the database
Check that `DefaultConnection` matches your SQL Server instance and that LocalDB is installed.

#### Starting from a fresh database
In the Package Manager Console, run `Drop-Database`, then run the app again. The `RoleSeeder` recreates the database, roles, amenities and SuperAdmin.

#### "Access Denied" on a page
Pages are protected by role. Log in with the role that page belongs to. After a role change, log in again to get the new role.

#### An image or document upload is rejected
Property images must be jpg, jpeg, png or webp and no larger than 5 MB.

## Technologies Used

- C#
- ASP.NET Core MVC
- Entity Framework Core (code-first migrations)
- SQL Server LocalDB
- ASP.NET Core Identity
- Razor Views, HTML, CSS, JavaScript and Bootstrap
- Visual Studio 2022
- Git and GitHub

## Author

Yashin Naidoo

Built as part of Programming 742 at Richfield Graduate Institute of Technology.
