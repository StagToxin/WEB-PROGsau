using VetClinic.Data;
using Microsoft.EntityFrameworkCore;
using VetClinic.Services;
using VetClinic.DTOs;
using VetClinic.Models;

namespace VetClinic.Services;

public interface IPetService
{
    Task<List<PetDto>> GetMyPetsAsync(CancellationToken ct = default);
    Task<List<PetDto>> GetPetsForStaffAsync(bool onlyWithMyVetAppointments = false, string? search = null, CancellationToken ct = default);
    Task<ServiceResult<PetDto>> GetPetByIdAsync(int petId, CancellationToken ct = default);
    Task<ServiceResult<int>> CreatePetAsync(PetUpsertInput input, int? explicitOwnerId = null, CancellationToken ct = default);
    Task<ServiceResult> UpdatePetAsync(int petId, PetUpsertInput input, CancellationToken ct = default);
    Task<ServiceResult> DeletePetAsync(int petId, CancellationToken ct = default);
    Task<ServiceResult> AddWeightLogAsync(PetWeightInput input, CancellationToken ct = default);
    Task<ServiceResult> DeleteWeightLogAsync(int weightLogId, CancellationToken ct = default);
}

public class PetService : IPetService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IUserDirectoryService _userDirectory;
    private readonly IResourceAuthorizationService _authz;
    private readonly IAuditService _audit;

    public PetService(
        AppDbContext db,
        ICurrentUserService currentUser,
        IUserDirectoryService userDirectory,
        IResourceAuthorizationService authz,
        IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _userDirectory = userDirectory;
        _authz = authz;
        _audit = audit;
    }

    public async Task<List<PetDto>> GetMyPetsAsync(CancellationToken ct = default)
    {
        if (_currentUser.UserId is null)
            return [];

        var ownerId = _currentUser.UserId.Value;
        var pets = await BasePetQuery()
            .Where(p => p.OwnerUserId == ownerId)
            .OrderBy(p => p.Name)
            .ToListAsync(ct);

        return await MapPetsAsync(pets, ct);
    }

    public async Task<List<PetDto>> GetPetsForStaffAsync(
        bool onlyWithMyVetAppointments = false,
        string? search = null,
        CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(RoleNames.Admin)
            && !_currentUser.IsInRole(RoleNames.ClinicManager)
            && !_currentUser.IsInRole(RoleNames.Veterinarian))
        {
            return [];
        }

        var query = BasePetQuery();

        if (onlyWithMyVetAppointments && _currentUser.UserId.HasValue)
        {
            var uid = _currentUser.UserId.Value;
            query = query.Where(p => p.Appointments.Any(a => a.Veterinarian.UserId == uid));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(p =>
                p.Name.ToLower().Contains(term)
                || p.Species.ToLower().Contains(term)
                || p.Breed.ToLower().Contains(term)
                || (p.MicrochipNumber != null && p.MicrochipNumber.ToLower().Contains(term)));
        }

        var pets = await query.OrderBy(p => p.Name).ToListAsync(ct);
        return await MapPetsAsync(pets, ct);
    }

    public async Task<ServiceResult<PetDto>> GetPetByIdAsync(int petId, CancellationToken ct = default)
    {
        var exists = await _db.Pets.AsNoTracking().AnyAsync(p => p.Id == petId, ct);
        if (!exists)
            return ServiceResult<PetDto>.NotFound("Evcil hayvan kaydı bulunamadı.");

        if (!await _authz.CanViewPetAsync(petId, ct))
            return ServiceResult<PetDto>.Forbidden("Başka bir üyeye ait evcil hayvan kaydını görüntüleyemezsiniz.");

        var pet = await BasePetQuery().FirstAsync(p => p.Id == petId, ct);
        var mapped = await MapPetsAsync([pet], ct);
        return ServiceResult<PetDto>.Ok(mapped[0]);
    }

    public async Task<ServiceResult<int>> CreatePetAsync(
        PetUpsertInput input,
        int? explicitOwnerId = null,
        CancellationToken ct = default)
    {
        if (_currentUser.UserId is null)
            return ServiceResult<int>.Forbidden();

        var ownerId = _currentUser.IsInRole(RoleNames.Admin) && explicitOwnerId.HasValue
            ? explicitOwnerId.Value
            : _currentUser.UserId.Value;

        if (input.BirthDate > DateOnly.FromDateTime(DateTime.Today))
            return ServiceResult<int>.Fail("Doğum tarihi gelecekte bir tarih olamaz.");

        var resolvedBreed = ResolveBreed(input.Breed, input.CustomBreed);

        var pet = new Pet
        {
            OwnerUserId = ownerId,
            Name = input.Name.Trim(),
            Species = input.Species.Trim(),
            Breed = resolvedBreed,
            Gender = input.Gender.Trim(),
            BirthDate = input.BirthDate,
            CurrentWeightKg = input.CurrentWeightKg,
            MicrochipNumber = string.IsNullOrWhiteSpace(input.MicrochipNumber) ? null : input.MicrochipNumber.Trim(),
            IsNeutered = input.IsNeutered,
            PhotoUrl = input.PhotoUrl,
            Notes = input.Notes?.Trim()
        };

        _db.Pets.Add(pet);
        await _db.SaveChangesAsync(ct);

        _db.PetWeightLogs.Add(new PetWeightLog
        {
            PetId = pet.Id,
            WeightKg = pet.CurrentWeightKg,
            MeasuredAt = DateTime.UtcNow,
            Note = "İlk kayıt kilosu",
            RecordedByUserId = _currentUser.UserId
        });

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Create", "Pet", pet.Id.ToString(), $"{pet.Name} ({pet.Species})", ct);

        return ServiceResult<int>.Created(pet.Id, "Evcil hayvan kaydı oluşturuldu.");
    }

    public async Task<ServiceResult> UpdatePetAsync(int petId, PetUpsertInput input, CancellationToken ct = default)
    {
        var pet = await _db.Pets.FirstOrDefaultAsync(p => p.Id == petId, ct);
        if (pet is null)
            return ServiceResult.NotFound("Evcil hayvan bulunamadı.");

        if (!await _authz.CanEditPetAsync(petId, ct))
            return ServiceResult.Forbidden("Bu evcil hayvan kaydını düzenleme yetkiniz yok.");

        if (input.BirthDate > DateOnly.FromDateTime(DateTime.Today))
            return ServiceResult.Fail("Doğum tarihi gelecekte bir tarih olamaz.");

        var previousWeight = pet.CurrentWeightKg;
        pet.Name = input.Name.Trim();
        pet.Species = input.Species.Trim();
        pet.Breed = ResolveBreed(input.Breed, input.CustomBreed);
        pet.Gender = input.Gender.Trim();
        pet.BirthDate = input.BirthDate;
        pet.CurrentWeightKg = input.CurrentWeightKg;
        pet.MicrochipNumber = string.IsNullOrWhiteSpace(input.MicrochipNumber) ? null : input.MicrochipNumber.Trim();
        pet.IsNeutered = input.IsNeutered;
        if (!string.IsNullOrWhiteSpace(input.PhotoUrl))
            pet.PhotoUrl = input.PhotoUrl;
        pet.Notes = input.Notes?.Trim();

        if (Math.Abs(previousWeight - input.CurrentWeightKg) >= 0.01m)
        {
            _db.PetWeightLogs.Add(new PetWeightLog
            {
                PetId = pet.Id,
                WeightKg = input.CurrentWeightKg,
                MeasuredAt = DateTime.UtcNow,
                Note = "Profil üzerinden kilo güncellemesi",
                RecordedByUserId = _currentUser.UserId
            });
        }

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Update", "Pet", pet.Id.ToString(), pet.Name, ct);

        return ServiceResult.Ok("Evcil hayvan bilgileri güncellendi.");
    }

    public async Task<ServiceResult> DeletePetAsync(int petId, CancellationToken ct = default)
    {
        var pet = await _db.Pets.FirstOrDefaultAsync(p => p.Id == petId, ct);
        if (pet is null)
            return ServiceResult.NotFound("Evcil hayvan bulunamadı.");

        if (!await _authz.CanEditPetAsync(petId, ct))
            return ServiceResult.Forbidden("Bu evcil hayvan kaydını silme yetkiniz yok.");

        pet.DeletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("SoftDelete", "Pet", pet.Id.ToString(), pet.Name, ct);

        return ServiceResult.Ok("Evcil hayvan kaydı silindi.");
    }

    public async Task<ServiceResult> AddWeightLogAsync(PetWeightInput input, CancellationToken ct = default)
    {
        var pet = await _db.Pets.FirstOrDefaultAsync(p => p.Id == input.PetId, ct);
        if (pet is null)
            return ServiceResult.NotFound("Evcil hayvan bulunamadı.");

        var canRecord = await _authz.CanEditPetAsync(input.PetId, ct)
            || _currentUser.IsInRole(RoleNames.Veterinarian)
            || _currentUser.IsInRole(RoleNames.ClinicManager);

        if (!canRecord)
            return ServiceResult.Forbidden();

        pet.CurrentWeightKg = input.WeightKg;
        _db.PetWeightLogs.Add(new PetWeightLog
        {
            PetId = pet.Id,
            WeightKg = input.WeightKg,
            MeasuredAt = DateTime.UtcNow,
            Note = string.IsNullOrWhiteSpace(input.Note) ? "Tartım kaydı" : input.Note.Trim(),
            RecordedByUserId = _currentUser.UserId
        });

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Ok("Yeni kilo ölçümü kaydedildi.");
    }

    public async Task<ServiceResult> DeleteWeightLogAsync(int weightLogId, CancellationToken ct = default)
    {
        var log = await _db.PetWeightLogs
            .Include(w => w.Pet)
            .FirstOrDefaultAsync(w => w.Id == weightLogId, ct);

        if (log is null)
            return ServiceResult.NotFound();

        if (!await _authz.CanEditPetAsync(log.PetId, ct))
            return ServiceResult.Forbidden();

        _db.PetWeightLogs.Remove(log);
        await _db.SaveChangesAsync(ct);

        var latest = await _db.PetWeightLogs
            .Where(w => w.PetId == log.PetId)
            .OrderByDescending(w => w.MeasuredAt)
            .FirstOrDefaultAsync(ct);

        if (latest is not null)
        {
            log.Pet.CurrentWeightKg = latest.WeightKg;
            await _db.SaveChangesAsync(ct);
        }

        return ServiceResult.Ok("Kilo kaydı silindi.");
    }

    private IQueryable<Pet> BasePetQuery()
    {
        return _db.Pets
            .AsNoTracking()
            .Include(p => p.WeightLogs)
            .Include(p => p.Vaccinations)
            .Include(p => p.Appointments);
    }

    private async Task<List<PetDto>> MapPetsAsync(List<Pet> pets, CancellationToken ct)
    {
        if (pets.Count == 0)
            return [];

        var owners = await _userDirectory.GetUsersByIdsAsync(pets.Select(p => p.OwnerUserId), ct);
        var today = DateOnly.FromDateTime(DateTime.Today);

        return pets.Select(p =>
        {
            owners.TryGetValue(p.OwnerUserId, out var owner);
            var months = (today.Year - p.BirthDate.Year) * 12 + today.Month - p.BirthDate.Month;
            var ageDisplay = months < 12
                ? $"{Math.Max(1, months)} Aylık"
                : $"{months / 12} Yaş {(months % 12 > 0 ? $"{months % 12} Ay" : string.Empty)}".Trim();

            var weights = p.WeightLogs
                .OrderByDescending(w => w.MeasuredAt)
                .Select(w => new PetWeightLogDto(w.Id, w.WeightKg, w.MeasuredAt, w.Note))
                .ToList();

            return new PetDto(
                p.Id,
                p.OwnerUserId,
                owner?.FullName ?? "Üye",
                owner?.Email ?? string.Empty,
                p.Name,
                p.Species,
                p.Breed,
                p.Gender,
                p.BirthDate,
                ageDisplay,
                p.CurrentWeightKg,
                p.MicrochipNumber,
                p.IsNeutered,
                p.PhotoUrl,
                p.Notes,
                p.Vaccinations.Count(v => v.DeletedAt == null),
                p.Appointments.Count(a => a.DeletedAt == null),
                weights);
        }).ToList();
    }

    private static string ResolveBreed(string breed, string? customBreed)
    {
        if (string.Equals(breed.Trim(), "Diğer", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(customBreed))
        {
            return customBreed.Trim();
        }

        return breed.Trim();
    }
}
