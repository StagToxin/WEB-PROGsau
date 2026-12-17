using VetClinic.Data;
using Microsoft.EntityFrameworkCore;
using VetClinic.Services;
using VetClinic.Models;

namespace VetClinic.Services;

public class ResourceAuthorizationService : IResourceAuthorizationService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IUserDirectoryService _userDirectory;

    public ResourceAuthorizationService(
        AppDbContext db,
        ICurrentUserService currentUser,
        IUserDirectoryService userDirectory)
    {
        _db = db;
        _currentUser = currentUser;
        _userDirectory = userDirectory;
    }

    public async Task<bool> CanManageClinicAsync(int clinicId, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
            return false;

        if (_currentUser.IsInRole(RoleNames.Admin))
            return true;

        if (_currentUser.IsInRole(RoleNames.ClinicManager))
        {
            var userId = _currentUser.UserId.Value;
            var managedId = await _userDirectory.GetManagedClinicIdAsync(userId, ct);
            if (managedId == clinicId)
                return true;

            return await _db.Clinics.AsNoTracking()
                .AnyAsync(c => c.Id == clinicId && c.ManagerUserId == userId, ct);
        }

        return false;
    }

    public async Task<bool> CanViewPetAsync(int petId, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
            return false;

        if (_currentUser.IsInRole(RoleNames.Admin)
            || _currentUser.IsInRole(RoleNames.ClinicManager)
            || _currentUser.IsInRole(RoleNames.Veterinarian))
        {
            return await _db.Pets.AsNoTracking().AnyAsync(p => p.Id == petId, ct);
        }

        var userId = _currentUser.UserId.Value;
        return await _db.Pets.AsNoTracking()
            .AnyAsync(p => p.Id == petId && p.OwnerUserId == userId, ct);
    }

    public async Task<bool> CanEditPetAsync(int petId, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
            return false;

        if (_currentUser.IsInRole(RoleNames.Admin))
            return await _db.Pets.AsNoTracking().AnyAsync(p => p.Id == petId, ct);

        var userId = _currentUser.UserId.Value;
        return await _db.Pets.AsNoTracking()
            .AnyAsync(p => p.Id == petId && p.OwnerUserId == userId, ct);
    }

    public async Task<bool> CanManageVaccinationForPetAsync(int petId, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
            return false;

        if (_currentUser.IsInRole(RoleNames.Admin)
            || _currentUser.IsInRole(RoleNames.ClinicManager)
            || _currentUser.IsInRole(RoleNames.Veterinarian))
        {
            return await _db.Pets.AsNoTracking().AnyAsync(p => p.Id == petId, ct);
        }

        var userId = _currentUser.UserId.Value;
        return await _db.Pets.AsNoTracking()
            .AnyAsync(p => p.Id == petId && p.OwnerUserId == userId, ct);
    }

    public async Task<bool> CanViewAppointmentAsync(int appointmentId, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
            return false;

        var appt = await _db.Appointments.AsNoTracking()
            .Select(a => new { a.Id, a.OwnerUserId, a.ClinicId, VetUserId = a.Veterinarian.UserId })
            .FirstOrDefaultAsync(a => a.Id == appointmentId, ct);

        if (appt is null)
            return false;

        if (_currentUser.IsInRole(RoleNames.Admin))
            return true;

        var userId = _currentUser.UserId.Value;

        if (_currentUser.IsInRole(RoleNames.ClinicManager) && await CanManageClinicAsync(appt.ClinicId, ct))
            return true;

        if (_currentUser.IsInRole(RoleNames.Veterinarian) && appt.VetUserId == userId)
            return true;

        return appt.OwnerUserId == userId;
    }

    public async Task<bool> CanDecideAppointmentAsync(int appointmentId, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
            return false;

        var appt = await _db.Appointments.AsNoTracking()
            .Select(a => new { a.Id, a.ClinicId, VetUserId = a.Veterinarian.UserId })
            .FirstOrDefaultAsync(a => a.Id == appointmentId, ct);

        if (appt is null)
            return false;

        if (_currentUser.IsInRole(RoleNames.Admin))
            return true;

        if (_currentUser.IsInRole(RoleNames.ClinicManager) && await CanManageClinicAsync(appt.ClinicId, ct))
            return true;

        return _currentUser.IsInRole(RoleNames.Veterinarian) && appt.VetUserId == _currentUser.UserId.Value;
    }

    public async Task<bool> CanCompleteAppointmentAsync(int appointmentId, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
            return false;

        var appt = await _db.Appointments.AsNoTracking()
            .Select(a => new { a.Id, VetUserId = a.Veterinarian.UserId })
            .FirstOrDefaultAsync(a => a.Id == appointmentId, ct);

        if (appt is null)
            return false;

        if (_currentUser.IsInRole(RoleNames.Admin))
            return true;

        return _currentUser.IsInRole(RoleNames.Veterinarian) && appt.VetUserId == _currentUser.UserId.Value;
    }

    public async Task<bool> CanCancelAppointmentAsync(int appointmentId, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
            return false;

        var appt = await _db.Appointments.AsNoTracking()
            .Select(a => new { a.Id, a.OwnerUserId, a.ClinicId, VetUserId = a.Veterinarian.UserId })
            .FirstOrDefaultAsync(a => a.Id == appointmentId, ct);

        if (appt is null)
            return false;

        if (_currentUser.IsInRole(RoleNames.Admin))
            return true;

        var userId = _currentUser.UserId.Value;
        if (appt.OwnerUserId == userId)
            return true;

        if (_currentUser.IsInRole(RoleNames.ClinicManager) && await CanManageClinicAsync(appt.ClinicId, ct))
            return true;

        return _currentUser.IsInRole(RoleNames.Veterinarian) && appt.VetUserId == userId;
    }

    public async Task<bool> CanViewInternalNotesAsync(int appointmentId, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
            return false;

        if (_currentUser.IsInRole(RoleNames.Admin) || _currentUser.IsInRole(RoleNames.Veterinarian))
            return true;

        if (_currentUser.IsInRole(RoleNames.ClinicManager))
        {
            var clinicId = await _db.Appointments.AsNoTracking()
                .Where(a => a.Id == appointmentId)
                .Select(a => a.ClinicId)
                .FirstOrDefaultAsync(ct);

            return clinicId > 0 && await CanManageClinicAsync(clinicId, ct);
        }

        return false;
    }
}
