using VetClinic.Data;
using Microsoft.EntityFrameworkCore;
using VetClinic.Services;
using VetClinic.DTOs;
using VetClinic.Models;

namespace VetClinic.Services;

public interface IClinicService
{
    Task<List<ClinicDto>> GetClinicsAsync(bool activeOnly = false, CancellationToken ct = default);
    Task<ClinicDto?> GetClinicByIdAsync(int id, CancellationToken ct = default);
    Task<List<int>> GetClinicOfferedServiceIdsAsync(int clinicId, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateClinicAsync(ClinicUpsertInput input, CancellationToken ct = default);
    Task<ServiceResult> UpdateClinicAsync(int id, ClinicUpsertInput input, CancellationToken ct = default);
    Task<ServiceResult> DeleteClinicAsync(int id, CancellationToken ct = default);
    Task<ServiceResult> AddWorkingHourAsync(WorkingHourInput input, CancellationToken ct = default);
    Task<ServiceResult> RemoveWorkingHourAsync(int workingHourId, CancellationToken ct = default);
    Task<ServiceResult> AddClosedDayAsync(ClosedDayInput input, CancellationToken ct = default);
    Task<ServiceResult> RemoveClosedDayAsync(int closedDayId, CancellationToken ct = default);

    Task<List<MedicalServiceDto>> GetMedicalServicesAsync(bool activeOnly = false, int? clinicId = null, CancellationToken ct = default);
    Task<MedicalServiceDto?> GetMedicalServiceByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateMedicalServiceAsync(MedicalServiceUpsertInput input, CancellationToken ct = default);
    Task<ServiceResult> UpdateMedicalServiceAsync(int id, MedicalServiceUpsertInput input, CancellationToken ct = default);
    Task<ServiceResult> DeleteMedicalServiceAsync(int id, CancellationToken ct = default);

    Task<List<SpecialtyDto>> GetSpecialtiesAsync(CancellationToken ct = default);
}

public class ClinicService : IClinicService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IResourceAuthorizationService _authz;
    private readonly IAuditService _audit;

    public ClinicService(
        AppDbContext db,
        ICurrentUserService currentUser,
        IResourceAuthorizationService authz,
        IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _authz = authz;
        _audit = audit;
    }

    public async Task<List<ClinicDto>> GetClinicsAsync(bool activeOnly = false, CancellationToken ct = default)
    {
        var query = _db.Clinics
            .AsNoTracking()
            .Include(c => c.WorkingHours)
            .Include(c => c.ClosedDays)
            .Include(c => c.Veterinarians)
            .AsQueryable();

        if (activeOnly)
            query = query.Where(c => c.IsActive);

        var clinics = await query.OrderBy(c => c.Id).ToListAsync(ct);
        return clinics.Select(MapClinic).ToList();
    }

    public async Task<ClinicDto?> GetClinicByIdAsync(int id, CancellationToken ct = default)
    {
        var clinic = await _db.Clinics
            .AsNoTracking()
            .Include(c => c.WorkingHours)
            .Include(c => c.ClosedDays)
            .Include(c => c.Veterinarians)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        return clinic is null ? null : MapClinic(clinic);
    }

    public async Task<List<int>> GetClinicOfferedServiceIdsAsync(int clinicId, CancellationToken ct = default)
    {
        return await _db.ClinicServices.AsNoTracking()
            .Where(cs => cs.ClinicId == clinicId && cs.IsActive)
            .Select(cs => cs.MedicalServiceId)
            .ToListAsync(ct);
    }

    public async Task<ServiceResult<int>> CreateClinicAsync(ClinicUpsertInput input, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(RoleNames.Admin))
            return ServiceResult<int>.Forbidden("Yeni klinik tanımlama yetkisi yalnızca sistem yöneticisine aittir.");

        var clinic = new Clinic
        {
            Name = input.Name.Trim(),
            City = input.City.Trim(),
            District = input.District.Trim(),
            Address = input.Address.Trim(),
            Phone = input.Phone.Trim(),
            Email = input.Email.Trim(),
            Description = input.Description?.Trim(),
            IsActive = input.IsActive
        };

        _db.Clinics.Add(clinic);
        await _db.SaveChangesAsync(ct);

        // Varsayılan hafta içi 09:00-12:30 & 13:30-18:00 çalışma saatleri
        foreach (var day in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday })
        {
            _db.ClinicWorkingHours.AddRange(
                new ClinicWorkingHour { ClinicId = clinic.Id, DayOfWeek = day, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(12, 30) },
                new ClinicWorkingHour { ClinicId = clinic.Id, DayOfWeek = day, StartTime = new TimeOnly(13, 30), EndTime = new TimeOnly(18, 0) });
        }

        _db.ClinicWorkingHours.Add(new ClinicWorkingHour
        {
            ClinicId = clinic.Id,
            DayOfWeek = DayOfWeek.Saturday,
            StartTime = new TimeOnly(9, 30),
            EndTime = new TimeOnly(14, 30)
        });

        await SyncClinicServicesAsync(clinic.Id, input.OfferedServiceIds, ct);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Create", "Clinic", clinic.Id.ToString(), clinic.Name, ct);

        return ServiceResult<int>.Created(clinic.Id, "Klinik başarıyla oluşturuldu.");
    }

    public async Task<ServiceResult> UpdateClinicAsync(int id, ClinicUpsertInput input, CancellationToken ct = default)
    {
        if (!await _authz.CanManageClinicAsync(id, ct))
            return ServiceResult.Forbidden();

        var clinic = await _db.Clinics.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (clinic is null)
            return ServiceResult.NotFound("Klinik bulunamadı.");

        clinic.Name = input.Name.Trim();
        clinic.City = input.City.Trim();
        clinic.District = input.District.Trim();
        clinic.Address = input.Address.Trim();
        clinic.Phone = input.Phone.Trim();
        clinic.Email = input.Email.Trim();
        clinic.Description = input.Description?.Trim();
        clinic.IsActive = input.IsActive;

        await SyncClinicServicesAsync(clinic.Id, input.OfferedServiceIds, ct);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Update", "Clinic", clinic.Id.ToString(), clinic.Name, ct);

        return ServiceResult.Ok("Klinik bilgileri güncellendi.");
    }

    public async Task<ServiceResult> DeleteClinicAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(RoleNames.Admin))
            return ServiceResult.Forbidden("Klinik silme yetkisi yalnızca sistem yöneticisine aittir.");

        var clinic = await _db.Clinics.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (clinic is null)
            return ServiceResult.NotFound("Klinik bulunamadı.");

        clinic.DeletedAt = DateTime.UtcNow;
        clinic.IsActive = false;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("SoftDelete", "Clinic", clinic.Id.ToString(), clinic.Name, ct);

        return ServiceResult.Ok("Klinik kaydı arşivlenerek pasife alındı.");
    }

    public async Task<ServiceResult> AddWorkingHourAsync(WorkingHourInput input, CancellationToken ct = default)
    {
        if (!await _authz.CanManageClinicAsync(input.ClinicId, ct))
            return ServiceResult.Forbidden();

        if (!input.IsClosed && input.EndTime <= input.StartTime)
            return ServiceResult.Fail("Bitiş saati başlangıç saatinden sonra olmalıdır.");

        if (input.IsClosed)
        {
            var existingDay = await _db.ClinicWorkingHours
                .Where(w => w.ClinicId == input.ClinicId && w.DayOfWeek == input.DayOfWeek)
                .ToListAsync(ct);
            _db.ClinicWorkingHours.RemoveRange(existingDay);
        }
        else
        {
            var closedEntries = await _db.ClinicWorkingHours
                .Where(w => w.ClinicId == input.ClinicId && w.DayOfWeek == input.DayOfWeek && w.IsClosed)
                .ToListAsync(ct);
            _db.ClinicWorkingHours.RemoveRange(closedEntries);
        }

        _db.ClinicWorkingHours.Add(new ClinicWorkingHour
        {
            ClinicId = input.ClinicId,
            DayOfWeek = input.DayOfWeek,
            StartTime = input.IsClosed ? new TimeOnly(0, 0) : input.StartTime,
            EndTime = input.IsClosed ? new TimeOnly(0, 0) : input.EndTime,
            IsClosed = input.IsClosed
        });

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Ok("Çalışma saati aralığı eklendi.");
    }

    public async Task<ServiceResult> RemoveWorkingHourAsync(int workingHourId, CancellationToken ct = default)
    {
        var item = await _db.ClinicWorkingHours.FirstOrDefaultAsync(w => w.Id == workingHourId, ct);
        if (item is null)
            return ServiceResult.NotFound();

        if (!await _authz.CanManageClinicAsync(item.ClinicId, ct))
            return ServiceResult.Forbidden();

        _db.ClinicWorkingHours.Remove(item);
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Ok("Çalışma saati aralığı silindi.");
    }

    public async Task<ServiceResult> AddClosedDayAsync(ClosedDayInput input, CancellationToken ct = default)
    {
        if (!await _authz.CanManageClinicAsync(input.ClinicId, ct))
            return ServiceResult.Forbidden();

        var exists = await _db.ClinicClosedDays
            .AnyAsync(c => c.ClinicId == input.ClinicId && c.Date == input.Date, ct);
        if (exists)
            return ServiceResult.Fail("Bu tarih klinik için zaten kapalı gün olarak tanımlı.");

        _db.ClinicClosedDays.Add(new ClinicClosedDay
        {
            ClinicId = input.ClinicId,
            Date = input.Date,
            Reason = input.Reason.Trim()
        });

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Ok("Kapalı gün eklendi.");
    }

    public async Task<ServiceResult> RemoveClosedDayAsync(int closedDayId, CancellationToken ct = default)
    {
        var item = await _db.ClinicClosedDays.FirstOrDefaultAsync(c => c.Id == closedDayId, ct);
        if (item is null)
            return ServiceResult.NotFound();

        if (!await _authz.CanManageClinicAsync(item.ClinicId, ct))
            return ServiceResult.Forbidden();

        _db.ClinicClosedDays.Remove(item);
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Ok("Kapalı gün kaldırıldı.");
    }

    public async Task<List<MedicalServiceDto>> GetMedicalServicesAsync(bool activeOnly = false, int? clinicId = null, CancellationToken ct = default)
    {
        var query = _db.MedicalServices.AsNoTracking().AsQueryable();

        if (activeOnly)
            query = query.Where(s => s.IsActive);

        if (clinicId.HasValue)
        {
            query = query.Where(s => s.ClinicServices.Any(cs => cs.ClinicId == clinicId.Value && cs.IsActive));
        }

        return await query
            .OrderBy(s => s.Category)
            .ThenBy(s => s.Name)
            .Select(s => new MedicalServiceDto(
                s.Id,
                s.Name,
                s.Category,
                s.Description,
                s.DurationMinutes,
                s.BasePrice,
                s.IsActive))
            .ToListAsync(ct);
    }

    public async Task<MedicalServiceDto?> GetMedicalServiceByIdAsync(int id, CancellationToken ct = default)
    {
        return await _db.MedicalServices.AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new MedicalServiceDto(
                s.Id,
                s.Name,
                s.Category,
                s.Description,
                s.DurationMinutes,
                s.BasePrice,
                s.IsActive))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<ServiceResult<int>> CreateMedicalServiceAsync(MedicalServiceUpsertInput input, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(RoleNames.Admin) && !_currentUser.IsInRole(RoleNames.ClinicManager))
            return ServiceResult<int>.Forbidden();

        var entity = new MedicalService
        {
            Name = input.Name.Trim(),
            Category = input.Category.Trim(),
            Description = input.Description?.Trim(),
            DurationMinutes = input.DurationMinutes,
            BasePrice = input.BasePrice,
            IsActive = input.IsActive
        };

        _db.MedicalServices.Add(entity);
        await _db.SaveChangesAsync(ct);

        // Yeni hizmeti tüm aktif kliniklere varsayılan olarak bağla
        var activeClinics = await _db.Clinics.Select(c => c.Id).ToListAsync(ct);
        foreach (var cid in activeClinics)
        {
            _db.ClinicServices.Add(new Models.ClinicService
            {
                ClinicId = cid,
                MedicalServiceId = entity.Id,
                IsActive = true
            });
        }

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Create", "MedicalService", entity.Id.ToString(), entity.Name, ct);

        return ServiceResult<int>.Created(entity.Id, "Hizmet başarıyla eklendi.");
    }

    public async Task<ServiceResult> UpdateMedicalServiceAsync(int id, MedicalServiceUpsertInput input, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(RoleNames.Admin) && !_currentUser.IsInRole(RoleNames.ClinicManager))
            return ServiceResult.Forbidden();

        var entity = await _db.MedicalServices.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (entity is null)
            return ServiceResult.NotFound("Hizmet bulunamadı.");

        entity.Name = input.Name.Trim();
        entity.Category = input.Category.Trim();
        entity.Description = input.Description?.Trim();
        entity.DurationMinutes = input.DurationMinutes;
        entity.BasePrice = input.BasePrice;
        entity.IsActive = input.IsActive;

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Update", "MedicalService", entity.Id.ToString(), entity.Name, ct);

        return ServiceResult.Ok("Hizmet bilgileri güncellendi.");
    }

    public async Task<ServiceResult> DeleteMedicalServiceAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(RoleNames.Admin))
            return ServiceResult.Forbidden("Hizmet silme işlemi yalnızca sistem yöneticisi tarafından yapılabilir.");

        var entity = await _db.MedicalServices.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (entity is null)
            return ServiceResult.NotFound("Hizmet bulunamadı.");

        entity.DeletedAt = DateTime.UtcNow;
        entity.IsActive = false;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("SoftDelete", "MedicalService", entity.Id.ToString(), entity.Name, ct);

        return ServiceResult.Ok("Hizmet pasife alınarak silindi.");
    }

    public async Task<List<SpecialtyDto>> GetSpecialtiesAsync(CancellationToken ct = default)
    {
        return await _db.Specialties.AsNoTracking()
            .OrderBy(s => s.Name)
            .Select(s => new SpecialtyDto(s.Id, s.Name, s.Description, s.TargetSpeciesCsv))
            .ToListAsync(ct);
    }

    private async Task SyncClinicServicesAsync(int clinicId, List<int> serviceIds, CancellationToken ct)
    {
        var targetIds = serviceIds.Distinct().ToList();
        if (targetIds.Count == 0)
        {
            targetIds = await _db.MedicalServices.Where(s => s.IsActive).Select(s => s.Id).ToListAsync(ct);
        }

        var existing = await _db.ClinicServices.Where(cs => cs.ClinicId == clinicId).ToListAsync(ct);
        _db.ClinicServices.RemoveRange(existing);

        foreach (var sid in targetIds)
        {
            _db.ClinicServices.Add(new Models.ClinicService
            {
                ClinicId = clinicId,
                MedicalServiceId = sid,
                IsActive = true
            });
        }
    }

    private static ClinicDto MapClinic(Clinic c)
    {
        var dayOrder = new[]
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
            DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
        };

        var hours = c.WorkingHours
            .OrderBy(w => Array.IndexOf(dayOrder, w.DayOfWeek))
            .ThenBy(w => w.StartTime)
            .Select(w => new WorkingIntervalDto(
                w.Id,
                w.DayOfWeek,
                PetCatalog.GetDayNameTr(w.DayOfWeek),
                w.StartTime.ToString("HH:mm"),
                w.EndTime.ToString("HH:mm"),
                w.IsClosed))
            .ToList();

        var closed = c.ClosedDays
            .OrderBy(d => d.Date)
            .Select(d => new ClinicClosedDayDto(d.Id, d.Date, d.Reason))
            .ToList();

        return new ClinicDto(
            c.Id,
            c.Name,
            c.City,
            c.District,
            c.Address,
            c.Phone,
            c.Email,
            c.Description,
            c.IsActive,
            c.ManagerUserId,
            c.Veterinarians.Count(v => v.IsActive && v.DeletedAt == null),
            hours,
            closed);
    }
}
