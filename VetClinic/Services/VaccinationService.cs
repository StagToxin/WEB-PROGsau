using VetClinic.Data;
using Microsoft.EntityFrameworkCore;
using VetClinic.Services;
using VetClinic.DTOs;
using VetClinic.Models;

namespace VetClinic.Services;

public interface IVaccinationService
{
    Task<List<VaccineCatalogItemDto>> GetCatalogAsync(string? species = null, CancellationToken ct = default);
    Task<List<PetVaccinationDto>> GetVaccinationsForOwnerAsync(int ownerUserId, CancellationToken ct = default);
    Task<ServiceResult<PetVaccinationScheduleDto>> GetScheduleByPetIdAsync(int petId, CancellationToken ct = default);
    Task<ServiceResult<List<PetVaccinationScheduleDto>>> GetScheduleByPetNameForCurrentUserAsync(string petName, CancellationToken ct = default);
    Task<PetVaccinationDto?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateAsync(PetVaccinationUpsertInput input, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(int id, PetVaccinationUpsertInput input, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default);
}

public class VaccinationService : IVaccinationService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IResourceAuthorizationService _authz;
    private readonly IAuditService _audit;

    public VaccinationService(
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

    public async Task<List<VaccineCatalogItemDto>> GetCatalogAsync(string? species = null, CancellationToken ct = default)
    {
        var query = _db.VaccineCatalogItems.AsNoTracking().Where(v => v.IsActive);

        if (!string.IsNullOrWhiteSpace(species))
        {
            var sp = species.Trim().ToLower();
            query = query.Where(v => v.TargetSpecies.ToLower() == "tümü" || v.TargetSpecies.ToLower() == sp);
        }

        return await query
            .OrderBy(v => v.Name)
            .Select(v => new VaccineCatalogItemDto(v.Id, v.Name, v.TargetSpecies, v.DefaultIntervalDays, v.Description))
            .ToListAsync(ct);
    }

    public async Task<List<PetVaccinationDto>> GetVaccinationsForOwnerAsync(int ownerUserId, CancellationToken ct = default)
    {
        var items = await _db.PetVaccinations
            .AsNoTracking()
            .Include(v => v.Pet)
            .Where(v => v.Pet.OwnerUserId == ownerUserId)
            .OrderBy(v => v.NextDoseDate ?? DateOnly.MaxValue)
            .ThenByDescending(v => v.AdministeredDate)
            .ToListAsync(ct);

        return items.Select(MapVaccination).ToList();
    }

    public async Task<ServiceResult<PetVaccinationScheduleDto>> GetScheduleByPetIdAsync(int petId, CancellationToken ct = default)
    {
        var pet = await _db.Pets.AsNoTracking().FirstOrDefaultAsync(p => p.Id == petId, ct);
        if (pet is null)
            return ServiceResult<PetVaccinationScheduleDto>.NotFound("Evcil hayvan bulunamadı.");

        if (!await _authz.CanViewPetAsync(petId, ct))
            return ServiceResult<PetVaccinationScheduleDto>.Forbidden("Bu evcil hayvanın aşı kayıtlarına erişim yetkiniz yok.");

        var records = await _db.PetVaccinations
            .AsNoTracking()
            .Include(v => v.Pet)
            .Where(v => v.PetId == petId)
            .OrderByDescending(v => v.AdministeredDate)
            .ToListAsync(ct);

        return ServiceResult<PetVaccinationScheduleDto>.Ok(BuildSchedule(pet, records));
    }

    public async Task<ServiceResult<List<PetVaccinationScheduleDto>>> GetScheduleByPetNameForCurrentUserAsync(
        string petName,
        CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
            return ServiceResult<List<PetVaccinationScheduleDto>>.Forbidden();

        if (string.IsNullOrWhiteSpace(petName))
            return ServiceResult<List<PetVaccinationScheduleDto>>.Fail("Evcil hayvan adı boş olamaz.");

        var term = petName.Trim().ToLower();
        var userId = _currentUser.UserId.Value;

        var query = _db.Pets.AsNoTracking().Where(p => p.Name.ToLower() == term || p.Name.ToLower().Contains(term));
        if (!_currentUser.IsInRole(RoleNames.Admin)
            && !_currentUser.IsInRole(RoleNames.Veterinarian)
            && !_currentUser.IsInRole(RoleNames.ClinicManager))
        {
            query = query.Where(p => p.OwnerUserId == userId);
        }

        var pets = await query.OrderBy(p => p.BirthDate).ToListAsync(ct);
        if (pets.Count == 0)
            return ServiceResult<List<PetVaccinationScheduleDto>>.NotFound($"'{petName}' adına sahip kayıtlı bir evcil hayvan bulunamadı.");

        var petIds = pets.Select(p => p.Id).ToList();
        var allRecords = await _db.PetVaccinations
            .AsNoTracking()
            .Include(v => v.Pet)
            .Where(v => petIds.Contains(v.PetId))
            .OrderByDescending(v => v.AdministeredDate)
            .ToListAsync(ct);

        var result = pets
            .Select(p => BuildSchedule(p, allRecords.Where(r => r.PetId == p.Id).ToList()))
            .ToList();

        return ServiceResult<List<PetVaccinationScheduleDto>>.Ok(result);
    }

    public async Task<PetVaccinationDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var item = await _db.PetVaccinations
            .AsNoTracking()
            .Include(v => v.Pet)
            .FirstOrDefaultAsync(v => v.Id == id, ct);

        if (item is null || !await _authz.CanViewPetAsync(item.PetId, ct))
            return null;

        return MapVaccination(item);
    }

    public async Task<ServiceResult<int>> CreateAsync(PetVaccinationUpsertInput input, CancellationToken ct = default)
    {
        if (!await _authz.CanManageVaccinationForPetAsync(input.PetId, ct))
            return ServiceResult<int>.Forbidden("Bu evcil hayvan için aşı kaydı oluşturma yetkiniz yok.");

        var resolved = await ResolveVaccineNameAndNextDoseAsync(input, ct);
        if (!resolved.Succeeded)
            return ServiceResult<int>.Fail(resolved.Message, resolved.StatusCode);

        var entity = new PetVaccination
        {
            PetId = input.PetId,
            VaccineCatalogItemId = input.VaccineCatalogItemId,
            VaccineName = resolved.Data.Name,
            AdministeredDate = input.AdministeredDate,
            NextDoseDate = resolved.Data.NextDoseDate,
            BatchNumber = string.IsNullOrWhiteSpace(input.BatchNumber) ? null : input.BatchNumber.Trim(),
            Notes = input.Notes?.Trim(),
            AppointmentId = input.AppointmentId,
            AdministeredByUserId = _currentUser.UserId
        };

        _db.PetVaccinations.Add(entity);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Create", "PetVaccination", entity.Id.ToString(), entity.VaccineName, ct);

        return ServiceResult<int>.Created(entity.Id, "Aşı kaydı başarıyla oluşturuldu.");
    }

    public async Task<ServiceResult> UpdateAsync(int id, PetVaccinationUpsertInput input, CancellationToken ct = default)
    {
        var entity = await _db.PetVaccinations.FirstOrDefaultAsync(v => v.Id == id, ct);
        if (entity is null)
            return ServiceResult.NotFound("Aşı kaydı bulunamadı.");

        if (!await _authz.CanManageVaccinationForPetAsync(entity.PetId, ct))
            return ServiceResult.Forbidden();

        var resolved = await ResolveVaccineNameAndNextDoseAsync(input, ct);
        if (!resolved.Succeeded)
            return ServiceResult.Fail(resolved.Message, resolved.StatusCode);

        entity.VaccineCatalogItemId = input.VaccineCatalogItemId;
        entity.VaccineName = resolved.Data.Name;
        entity.AdministeredDate = input.AdministeredDate;
        entity.NextDoseDate = resolved.Data.NextDoseDate;
        entity.BatchNumber = string.IsNullOrWhiteSpace(input.BatchNumber) ? null : input.BatchNumber.Trim();
        entity.Notes = input.Notes?.Trim();
        entity.AppointmentId = input.AppointmentId;

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Update", "PetVaccination", entity.Id.ToString(), entity.VaccineName, ct);

        return ServiceResult.Ok("Aşı kaydı güncellendi.");
    }

    public async Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        var entity = await _db.PetVaccinations.FirstOrDefaultAsync(v => v.Id == id, ct);
        if (entity is null)
            return ServiceResult.NotFound("Aşı kaydı bulunamadı.");

        if (!await _authz.CanManageVaccinationForPetAsync(entity.PetId, ct))
            return ServiceResult.Forbidden();

        entity.DeletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("SoftDelete", "PetVaccination", entity.Id.ToString(), entity.VaccineName, ct);

        return ServiceResult.Ok("Aşı kaydı silindi.");
    }

    private async Task<ServiceResult<(string Name, DateOnly? NextDoseDate)>> ResolveVaccineNameAndNextDoseAsync(
        PetVaccinationUpsertInput input,
        CancellationToken ct)
    {
        var isStaff = _currentUser.IsInRole(RoleNames.Admin)
            || _currentUser.IsInRole(RoleNames.ClinicManager)
            || _currentUser.IsInRole(RoleNames.Veterinarian);

        if (input.VaccineCatalogItemId.HasValue && input.VaccineCatalogItemId.Value > 0)
        {
            var catalog = await _db.VaccineCatalogItems.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == input.VaccineCatalogItemId.Value, ct);
            if (catalog is null)
                return ServiceResult<(string, DateOnly?)>.Fail("Seçilen katalog aşısı bulunamadı.");

            var nextDose = input.NextDoseDate ?? input.AdministeredDate.AddDays(catalog.DefaultIntervalDays);
            if (nextDose < input.AdministeredDate)
                return ServiceResult<(string, DateOnly?)>.Fail("Sonraki doz tarihi yapıldığı tarihten önce olamaz.");

            return ServiceResult<(string, DateOnly?)>.Ok((catalog.Name, nextDose));
        }

        if (!string.IsNullOrWhiteSpace(input.CustomVaccineName))
        {
            if (!isStaff)
                return ServiceResult<(string, DateOnly?)>.Forbidden("Katalog dışı serbest aşı adı yalnızca veteriner hekim veya klinik yönetimi tarafından girilebilir.");

            if (input.NextDoseDate.HasValue && input.NextDoseDate.Value < input.AdministeredDate)
                return ServiceResult<(string, DateOnly?)>.Fail("Sonraki doz tarihi yapıldığı tarihten önce olamaz.");

            return ServiceResult<(string, DateOnly?)>.Ok((input.CustomVaccineName.Trim(), input.NextDoseDate));
        }

        return ServiceResult<(string, DateOnly?)>.Fail("Lütfen aşı kataloğundan bir aşı seçiniz.");
    }

    private static PetVaccinationScheduleDto BuildSchedule(Pet pet, List<PetVaccination> records)
    {
        var mapped = records.Select(MapVaccination).ToList();
        var past = mapped.OrderByDescending(x => x.AdministeredDate).ToList();
        var upcoming = mapped
            .Where(x => x.NextDoseDate.HasValue)
            .OrderBy(x => x.NextDoseDate)
            .ToList();

        return new PetVaccinationScheduleDto(
            pet.Id,
            pet.Name,
            pet.Species,
            pet.Breed,
            pet.BirthDate,
            past,
            upcoming);
    }

    private static PetVaccinationDto MapVaccination(PetVaccination v)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        int? daysLeft = v.NextDoseDate.HasValue
            ? v.NextDoseDate.Value.DayNumber - today.DayNumber
            : null;

        var isUpcoming = daysLeft.HasValue && daysLeft.Value >= 0 && daysLeft.Value <= 60;
        var isOverdue = daysLeft.HasValue && daysLeft.Value < 0;

        return new PetVaccinationDto(
            v.Id,
            v.PetId,
            v.Pet.Name,
            v.Pet.Species,
            v.Pet.Breed,
            v.VaccineCatalogItemId,
            v.VaccineName,
            v.AdministeredDate,
            v.NextDoseDate,
            daysLeft,
            isUpcoming,
            isOverdue,
            v.BatchNumber,
            v.Notes,
            v.AppointmentId);
    }
}
