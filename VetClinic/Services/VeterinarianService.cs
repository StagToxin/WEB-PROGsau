using VetClinic.Data;
using Microsoft.EntityFrameworkCore;
using VetClinic.Services;
using VetClinic.DTOs;
using VetClinic.Models;

namespace VetClinic.Services;

public interface IVeterinarianService
{
    Task<List<VeterinarianDto>> GetVeterinariansAsync(
        int? clinicId = null,
        int? specialtyId = null,
        int? serviceId = null,
        string? search = null,
        bool activeOnly = false,
        CancellationToken ct = default);

    Task<VeterinarianDto?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<VeterinarianDto?> GetByUserIdAsync(int userId, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateAsync(VeterinarianUpsertInput input, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(int id, VeterinarianUpsertInput input, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
    Task<ServiceResult> AddScheduleAsync(VetScheduleInput input, CancellationToken ct = default);
    Task<ServiceResult> RemoveScheduleAsync(int scheduleId, CancellationToken ct = default);
    Task<ServiceResult> AddLeaveAsync(VetLeaveInput input, CancellationToken ct = default);
    Task<ServiceResult> RemoveLeaveAsync(int leaveId, CancellationToken ct = default);
}

public class VeterinarianService : IVeterinarianService
{
    private readonly AppDbContext _db;
    private readonly IUserDirectoryService _userDirectory;
    private readonly IResourceAuthorizationService _authz;
    private readonly IAuditService _audit;

    public VeterinarianService(
        AppDbContext db,
        IUserDirectoryService userDirectory,
        IResourceAuthorizationService authz,
        IAuditService audit)
    {
        _db = db;
        _userDirectory = userDirectory;
        _authz = authz;
        _audit = audit;
    }

    public async Task<List<VeterinarianDto>> GetVeterinariansAsync(
        int? clinicId = null,
        int? specialtyId = null,
        int? serviceId = null,
        string? search = null,
        bool activeOnly = false,
        CancellationToken ct = default)
    {
        var query = BaseVetQuery();

        if (activeOnly)
            query = query.Where(v => v.IsActive && v.Clinic.IsActive);

        if (clinicId.HasValue)
            query = query.Where(v => v.ClinicId == clinicId.Value);

        if (specialtyId.HasValue)
            query = query.Where(v => v.VeterinarianSpecialties.Any(vs => vs.SpecialtyId == specialtyId.Value));

        if (serviceId.HasValue)
            query = query.Where(v => v.VeterinarianServices.Any(vs => vs.MedicalServiceId == serviceId.Value));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(v =>
                v.FullName.ToLower().Contains(term)
                || v.Clinic.Name.ToLower().Contains(term)
                || v.VeterinarianSpecialties.Any(vs => vs.Specialty.Name.ToLower().Contains(term)));
        }

        var list = await query.OrderBy(v => v.ClinicId).ThenBy(v => v.FullName).ToListAsync(ct);
        return list.Select(MapVet).ToList();
    }

    public async Task<VeterinarianDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var vet = await BaseVetQuery().FirstOrDefaultAsync(v => v.Id == id, ct);
        return vet is null ? null : MapVet(vet);
    }

    public async Task<VeterinarianDto?> GetByUserIdAsync(int userId, CancellationToken ct = default)
    {
        var vet = await BaseVetQuery().FirstOrDefaultAsync(v => v.UserId == userId, ct);
        return vet is null ? null : MapVet(vet);
    }

    public async Task<ServiceResult<int>> CreateAsync(VeterinarianUpsertInput input, CancellationToken ct = default)
    {
        if (!await _authz.CanManageClinicAsync(input.ClinicId, ct))
            return ServiceResult<int>.Forbidden("Bu kliniğe veteriner hekim ekleme yetkiniz yok.");

        var password = string.IsNullOrWhiteSpace(input.InitialPassword)
            ? "Hekim123!"
            : input.InitialPassword.Trim();

        var userRes = await _userDirectory.CreateStaffUserAsync(
            input.Email,
            $"{input.Title.Trim()} {input.FullName.Trim()}",
            input.Phone,
            password,
            RoleNames.Veterinarian,
            ct: ct);

        if (!userRes.Succeeded)
            return ServiceResult<int>.Fail(userRes.Message);

        var vet = new Veterinarian
        {
            UserId = userRes.Data,
            ClinicId = input.ClinicId,
            FullName = input.FullName.Trim(),
            Title = input.Title.Trim(),
            LicenseNumber = input.LicenseNumber.Trim(),
            Phone = input.Phone.Trim(),
            Email = input.Email.Trim().ToLowerInvariant(),
            Biography = input.Biography?.Trim(),
            YearsOfExperience = input.YearsOfExperience,
            IsActive = input.IsActive
        };

        _db.Veterinarians.Add(vet);
        await _db.SaveChangesAsync(ct);

        await SyncSpecialtiesAndServicesAsync(vet.Id, input.SpecialtyIds, input.ServiceIds, ct);

        // Varsayılan haftalık çalışma programı
        foreach (var day in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday })
        {
            _db.VeterinarianSchedules.Add(new VeterinarianSchedule
            {
                VeterinarianId = vet.Id,
                DayOfWeek = day,
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(18, 0),
                IsWorking = true
            });
        }

        _db.VeterinarianSchedules.Add(new VeterinarianSchedule
        {
            VeterinarianId = vet.Id,
            DayOfWeek = DayOfWeek.Saturday,
            StartTime = new TimeOnly(9, 30),
            EndTime = new TimeOnly(14, 30),
            IsWorking = true
        });

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Create", "Veterinarian", vet.Id.ToString(), vet.FullName, ct);

        return ServiceResult<int>.Created(vet.Id, "Veteriner hekim ve kullanıcı hesabı başarıyla oluşturuldu.");
    }

    public async Task<ServiceResult> UpdateAsync(int id, VeterinarianUpsertInput input, CancellationToken ct = default)
    {
        var vet = await _db.Veterinarians.FirstOrDefaultAsync(v => v.Id == id, ct);
        if (vet is null)
            return ServiceResult.NotFound("Veteriner hekim bulunamadı.");

        if (!await _authz.CanManageClinicAsync(vet.ClinicId, ct)
            || !await _authz.CanManageClinicAsync(input.ClinicId, ct))
        {
            return ServiceResult.Forbidden();
        }

        vet.ClinicId = input.ClinicId;
        vet.FullName = input.FullName.Trim();
        vet.Title = input.Title.Trim();
        vet.LicenseNumber = input.LicenseNumber.Trim();
        vet.Phone = input.Phone.Trim();
        vet.Email = input.Email.Trim().ToLowerInvariant();
        vet.Biography = input.Biography?.Trim();
        vet.YearsOfExperience = input.YearsOfExperience;
        vet.IsActive = input.IsActive;

        await SyncSpecialtiesAndServicesAsync(vet.Id, input.SpecialtyIds, input.ServiceIds, ct);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Update", "Veterinarian", vet.Id.ToString(), vet.FullName, ct);

        return ServiceResult.Ok("Veteriner hekim bilgileri güncellendi.");
    }

    public async Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        var vet = await _db.Veterinarians.FirstOrDefaultAsync(v => v.Id == id, ct);
        if (vet is null)
            return ServiceResult.NotFound("Veteriner hekim bulunamadı.");

        if (!await _authz.CanManageClinicAsync(vet.ClinicId, ct))
            return ServiceResult.Forbidden();

        vet.DeletedAt = DateTime.UtcNow;
        vet.IsActive = false;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("SoftDelete", "Veterinarian", vet.Id.ToString(), vet.FullName, ct);

        return ServiceResult.Ok("Veteriner hekim kaydı pasife alındı.");
    }

    public async Task<ServiceResult> AddScheduleAsync(VetScheduleInput input, CancellationToken ct = default)
    {
        var vet = await _db.Veterinarians.AsNoTracking().FirstOrDefaultAsync(v => v.Id == input.VeterinarianId, ct);
        if (vet is null)
            return ServiceResult.NotFound("Hekim bulunamadı.");

        if (!await _authz.CanManageClinicAsync(vet.ClinicId, ct))
            return ServiceResult.Forbidden();

        if (input.IsWorking && input.EndTime <= input.StartTime)
            return ServiceResult.Fail("Bitiş saati başlangıç saatinden sonra olmalıdır.");

        _db.VeterinarianSchedules.Add(new VeterinarianSchedule
        {
            VeterinarianId = input.VeterinarianId,
            DayOfWeek = input.DayOfWeek,
            StartTime = input.StartTime,
            EndTime = input.EndTime,
            IsWorking = input.IsWorking
        });

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Ok("Hekim çalışma aralığı eklendi.");
    }

    public async Task<ServiceResult> RemoveScheduleAsync(int scheduleId, CancellationToken ct = default)
    {
        var item = await _db.VeterinarianSchedules
            .Include(s => s.Veterinarian)
            .FirstOrDefaultAsync(s => s.Id == scheduleId, ct);

        if (item is null)
            return ServiceResult.NotFound();

        if (!await _authz.CanManageClinicAsync(item.Veterinarian.ClinicId, ct))
            return ServiceResult.Forbidden();

        _db.VeterinarianSchedules.Remove(item);
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Ok("Çalışma aralığı kaldırıldı.");
    }

    public async Task<ServiceResult> AddLeaveAsync(VetLeaveInput input, CancellationToken ct = default)
    {
        var vet = await _db.Veterinarians.AsNoTracking().FirstOrDefaultAsync(v => v.Id == input.VeterinarianId, ct);
        if (vet is null)
            return ServiceResult.NotFound("Hekim bulunamadı.");

        if (!await _authz.CanManageClinicAsync(vet.ClinicId, ct))
            return ServiceResult.Forbidden();

        if (input.EndDateTime <= input.StartDateTime)
            return ServiceResult.Fail("İzin bitiş tarihi başlangıç tarihinden sonra olmalıdır.");

        _db.VeterinarianLeaves.Add(new VeterinarianLeave
        {
            VeterinarianId = input.VeterinarianId,
            StartDateTime = input.StartDateTime,
            EndDateTime = input.EndDateTime,
            Reason = input.Reason.Trim()
        });

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Ok("Hekim izin kaydı eklendi.");
    }

    public async Task<ServiceResult> RemoveLeaveAsync(int leaveId, CancellationToken ct = default)
    {
        var item = await _db.VeterinarianLeaves
            .Include(l => l.Veterinarian)
            .FirstOrDefaultAsync(l => l.Id == leaveId, ct);

        if (item is null)
            return ServiceResult.NotFound();

        if (!await _authz.CanManageClinicAsync(item.Veterinarian.ClinicId, ct))
            return ServiceResult.Forbidden();

        _db.VeterinarianLeaves.Remove(item);
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Ok("Hekim izin kaydı kaldırıldı.");
    }

    private IQueryable<Veterinarian> BaseVetQuery()
    {
        return _db.Veterinarians
            .AsNoTracking()
            .Include(v => v.Clinic)
            .Include(v => v.VeterinarianSpecialties)
                .ThenInclude(vs => vs.Specialty)
            .Include(v => v.VeterinarianServices)
                .ThenInclude(vs => vs.MedicalService)
            .Include(v => v.Schedules)
            .Include(v => v.Leaves);
    }

    private async Task SyncSpecialtiesAndServicesAsync(
        int vetId,
        List<int> specialtyIds,
        List<int> serviceIds,
        CancellationToken ct)
    {
        var existingSp = await _db.VeterinarianSpecialties.Where(x => x.VeterinarianId == vetId).ToListAsync(ct);
        _db.VeterinarianSpecialties.RemoveRange(existingSp);

        foreach (var spId in specialtyIds.Distinct())
        {
            _db.VeterinarianSpecialties.Add(new VeterinarianSpecialty
            {
                VeterinarianId = vetId,
                SpecialtyId = spId
            });
        }

        var existingSrv = await _db.VeterinarianServices.Where(x => x.VeterinarianId == vetId).ToListAsync(ct);
        _db.VeterinarianServices.RemoveRange(existingSrv);

        foreach (var srvId in serviceIds.Distinct())
        {
            _db.VeterinarianServices.Add(new Models.VeterinarianService
            {
                VeterinarianId = vetId,
                MedicalServiceId = srvId
            });
        }
    }

    private static VeterinarianDto MapVet(Veterinarian v)
    {
        var dayOrder = new[]
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
            DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
        };

        var schedules = v.Schedules
            .OrderBy(s => Array.IndexOf(dayOrder, s.DayOfWeek))
            .ThenBy(s => s.StartTime)
            .Select(s => new VeterinarianScheduleDto(
                s.Id,
                s.DayOfWeek,
                PetCatalog.GetDayNameTr(s.DayOfWeek),
                s.StartTime.ToString("HH:mm"),
                s.EndTime.ToString("HH:mm"),
                s.IsWorking))
            .ToList();

        var leaves = v.Leaves
            .OrderByDescending(l => l.StartDateTime)
            .Select(l => new VeterinarianLeaveDto(l.Id, l.StartDateTime, l.EndDateTime, l.Reason))
            .ToList();

        return new VeterinarianDto(
            v.Id,
            v.UserId,
            v.ClinicId,
            v.Clinic.Name,
            v.FullName,
            v.Title,
            v.LicenseNumber,
            v.Phone,
            v.Email,
            v.Biography,
            v.YearsOfExperience,
            v.IsActive,
            v.VeterinarianSpecialties.Select(x => x.Specialty.Name).OrderBy(x => x).ToList(),
            v.VeterinarianSpecialties.Select(x => x.SpecialtyId).ToList(),
            v.VeterinarianServices.Select(x => x.MedicalService.Name).OrderBy(x => x).ToList(),
            v.VeterinarianServices.Select(x => x.MedicalServiceId).ToList(),
            schedules,
            leaves);
    }
}
