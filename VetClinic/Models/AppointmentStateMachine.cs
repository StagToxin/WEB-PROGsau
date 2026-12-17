using VetClinic.Models;

namespace VetClinic.Models;

public static class AppointmentStateMachine
{
    private static readonly Dictionary<AppointmentStatus, HashSet<AppointmentStatus>> AllowedTransitions = new()
    {
        [AppointmentStatus.Pending] =
        [
            AppointmentStatus.Approved,
            AppointmentStatus.Rejected,
            AppointmentStatus.Cancelled
        ],
        [AppointmentStatus.Approved] =
        [
            AppointmentStatus.Completed,
            AppointmentStatus.Cancelled,
            AppointmentStatus.Rejected
        ],
        [AppointmentStatus.Rejected] = [],
        [AppointmentStatus.Completed] = [],
        [AppointmentStatus.Cancelled] = []
    };

    public static bool CanTransition(AppointmentStatus current, AppointmentStatus target)
    {
        return AllowedTransitions.TryGetValue(current, out var allowed) && allowed.Contains(target);
    }

    public static bool BlocksTimeSlot(AppointmentStatus status)
    {
        return status is AppointmentStatus.Pending or AppointmentStatus.Approved;
    }

    public static bool CountsTowardRevenue(AppointmentStatus status)
    {
        return status is AppointmentStatus.Approved or AppointmentStatus.Completed;
    }

    public static string GetDisplayName(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Pending => "Bekliyor",
        AppointmentStatus.Approved => "Onaylandı",
        AppointmentStatus.Rejected => "Reddedildi",
        AppointmentStatus.Completed => "Tamamlandı",
        AppointmentStatus.Cancelled => "İptal Edildi",
        _ => status.ToString()
    };

    public static string GetBadgeColor(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Pending => "warning",
        AppointmentStatus.Approved => "teal",
        AppointmentStatus.Rejected => "danger",
        AppointmentStatus.Completed => "success",
        AppointmentStatus.Cancelled => "secondary",
        _ => "secondary"
    };

    public static string GetChannelName(BookingChannel channel) => channel switch
    {
        BookingChannel.Web => "Web",
        BookingChannel.Api => "REST API",
        BookingChannel.Mcp => "MCP Asistan",
        _ => channel.ToString()
    };
}
