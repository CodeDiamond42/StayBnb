namespace StayBnb.Models
{
    // All enums for the project live in this one file (lean layout).

    public enum PropertyType
    {
        Apartment,
        House,
        Cabin,
        Villa,
        Cottage,
        Guesthouse,
        Other
    }

    // Flow from the brief: Pending -> Approved -> CheckedIn (-> Completed)
    public enum BookingStatus
    {
        Pending,
        Approved,
        Rejected,
        Cancelled,
        CheckedIn,
        Completed
    }

    public enum PaymentStatus
    {
        Pending,
        Paid,
        Failed,
        Refunded
    }

    public enum ApplicationStatus
    {
        Pending,
        Approved,
        Rejected
    }

    public enum ActivityType
    {
        Login,
        Logout,
        Registration,
        RoleChange,
        HostApplication,
        PropertyUpdate,
        BookingStatusChange,
        Payment,
        CheckIn,
        DocumentVerification,
        Message,
        Security
    }

    public enum NotificationType
    {
        General,
        HostApplication,
        AdditionalPropertyApplication,
        BookingRequest,
        BookingApproved,
        BookingRejected,
        PaymentReceived,
        CheckIn,
        DocumentVerified,
        NewMessage,
        Success
    }

    public enum CheckInStatus
    {
        NotStarted,
        InProgress,
        Submitted,   // guest finished all steps, waiting for host
        Verified,    // host approved documents -> booking becomes CheckedIn
        Rejected
    }

    public enum DocumentStatus
    {
        Pending,
        Verified,
        Rejected
    }
}