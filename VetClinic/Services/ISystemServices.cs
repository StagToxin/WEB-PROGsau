using VetClinic.Services;

namespace VetClinic.Services;

public interface ICurrentUserService
{
    int? UserId { get; }
    string? Email { get; }
    string? FullName { get; }
    bool IsAuthenticated { get; }
    string? IpAddress { get; }
    bool IsInRole(string role);
}

public record UserSummaryDto(
    int Id,
    string Email,
    string FullName,
    string? PhoneNumber,
    IReadOnlyList<string> Roles,
    int? ManagedClinicId,
    bool TwoFactorEnabled,
    bool IsLockedOut
);

public interface IUserDirectoryService
{
    Task<UserSummaryDto?> GetUserByIdAsync(int userId, CancellationToken ct = default);
    Task<Dictionary<int, UserSummaryDto>> GetUsersByIdsAsync(IEnumerable<int> userIds, CancellationToken ct = default);
    Task<List<UserSummaryDto>> GetAllUsersAsync(CancellationToken ct = default);
    Task<int?> GetManagedClinicIdAsync(int userId, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateStaffUserAsync(
        string email,
        string fullName,
        string phone,
        string password,
        string role,
        int? managedClinicId = null,
        CancellationToken ct = default);
    Task<ServiceResult> AssignClinicManagerAsync(int userId, int? clinicId, CancellationToken ct = default);
}

public interface IResourceAuthorizationService
{
    Task<bool> CanManageClinicAsync(int clinicId, CancellationToken ct = default);
    Task<bool> CanViewPetAsync(int petId, CancellationToken ct = default);
    Task<bool> CanEditPetAsync(int petId, CancellationToken ct = default);
    Task<bool> CanManageVaccinationForPetAsync(int petId, CancellationToken ct = default);
    Task<bool> CanViewAppointmentAsync(int appointmentId, CancellationToken ct = default);
    Task<bool> CanDecideAppointmentAsync(int appointmentId, CancellationToken ct = default);
    Task<bool> CanCompleteAppointmentAsync(int appointmentId, CancellationToken ct = default);
    Task<bool> CanCancelAppointmentAsync(int appointmentId, CancellationToken ct = default);
    Task<bool> CanViewInternalNotesAsync(int appointmentId, CancellationToken ct = default);
}

public interface IEmailSenderService
{
    Task SendEmailAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default);
}

public interface IAuditService
{
    Task LogAsync(string action, string entityName, string? entityId = null, string? details = null, CancellationToken ct = default);
}
