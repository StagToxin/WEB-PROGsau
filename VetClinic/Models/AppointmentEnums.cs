namespace VetClinic.Models;

public enum AppointmentStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
    Completed = 3,
    Cancelled = 4
}

public enum BookingChannel
{
    Web = 0,
    Api = 1,
    Mcp = 2
}
