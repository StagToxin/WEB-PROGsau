using VetClinic.Data;
using Microsoft.EntityFrameworkCore;
using VetClinic.Services;
using VetClinic.DTOs;
using VetClinic.Models;

namespace VetClinic.Services;

public interface IAppointmentService
{
    Task<ServiceResult<List<AvailableVetSlotDto>>> GetAvailableSlotsAsync(
        int serviceId,
        DateOnly date,
        int? clinicId = null,
        int? petId = null,
        CancellationToken ct = default);

    Task<List<AppointmentDto>> GetAppointmentsForCurrentUserAsync(
        AppointmentStatus? status = null,
        int? clinicId = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CancellationToken ct = default);

    Task<ServiceResult<AppointmentDto>> GetByIdAsync(int appointmentId, CancellationToken ct = default);
    Task<ServiceResult<AppointmentDto>> CreateAppointmentAsync(CreateAppointmentInput input, CancellationToken ct = default);
    Task<ServiceResult> ApproveAsync(int appointmentId, CancellationToken ct = default);
    Task<ServiceResult> RejectAsync(int appointmentId, string rejectionReason, CancellationToken ct = default);
    Task<ServiceResult> CancelAsync(int appointmentId, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(int appointmentId, CancellationToken ct = default);
}

public class AppointmentService : IAppointmentService
{
    public const int SlotStepMinutes = 15;
    public const int MinAdvanceHours = 2;
    public const int MaxAdvanceDays = 60;

    private readonly AppDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IUserDirectoryService _userDirectory;
    private readonly IResourceAuthorizationService _authz;
    private readonly IAuditService _audit;

    public AppointmentService(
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

    public async Task<ServiceResult<List<AvailableVetSlotDto>>> GetAvailableSlotsAsync(
        int serviceId,
        DateOnly date,
        int? clinicId = null,
        int? petId = null,
        CancellationToken ct = default)
    {
        var service = await _db.MedicalServices.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == serviceId && s.IsActive, ct);

        if (service is null)
            return ServiceResult<List<AvailableVetSlotDto>>.NotFound("Seçilen hizmet bulunamadı veya aktif değil.");

        var today = DateOnly.FromDateTime(DateTime.Now);
        if (date < today)
            return ServiceResult<List<AvailableVetSlotDto>>.Fail("Geçmiş bir tarih için müsait saat sorgulanamaz.");

        if (date > today.AddDays(MaxAdvanceDays))
            return ServiceResult<List<AvailableVetSlotDto>>.Fail($"En fazla {MaxAdvanceDays} gün sonrasına kadar randevu alınabilir.");

        string? petSpecies = null;
        if (petId.HasValue && petId.Value > 0)
        {
            petSpecies = await _db.Pets.AsNoTracking()
                .Where(p => p.Id == petId.Value)
                .Select(p => p.Species)
                .FirstOrDefaultAsync(ct);
        }

        var vetsQuery = _db.Veterinarians
            .AsNoTracking()
            .Include(v => v.Clinic)
                .ThenInclude(c => c.WorkingHours)
            .Include(v => v.Clinic)
                .ThenInclude(c => c.ClosedDays)
            .Include(v => v.VeterinarianSpecialties)
                .ThenInclude(vs => vs.Specialty)
            .Include(v => v.Schedules)
            .Include(v => v.Leaves)
            .Where(v => v.IsActive && v.Clinic.IsActive)
            .Where(v => v.VeterinarianServices.Any(vs => vs.MedicalServiceId == serviceId))
            .Where(v => v.Clinic.ClinicServices.Any(cs => cs.MedicalServiceId == serviceId && cs.IsActive));

        if (clinicId.HasValue && clinicId.Value > 0)
            vetsQuery = vetsQuery.Where(v => v.ClinicId == clinicId.Value);

        var vets = await vetsQuery.ToListAsync(ct);
        if (vets.Count == 0)
            return ServiceResult<List<AvailableVetSlotDto>>.Ok([]);

        var vetIds = vets.Select(v => v.Id).ToList();
        var dayStart = date.ToDateTime(TimeOnly.MinValue);
        var dayEnd = date.AddDays(1).ToDateTime(TimeOnly.MinValue);

        var activeAppointments = await _db.Appointments.AsNoTracking()
            .Where(a => vetIds.Contains(a.VeterinarianId))
            .Where(a => a.StartTime < dayEnd && a.EndTime > dayStart)
            .Where(a => a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.Approved)
            .Select(a => new { a.VeterinarianId, a.StartTime, a.EndTime })
            .ToListAsync(ct);

        var earliestAllowed = DateTime.Now.AddHours(MinAdvanceHours);
        var result = new List<AvailableVetSlotDto>();

        foreach (var vet in vets)
        {
            if (vet.Clinic.ClosedDays.Any(cd => cd.Date == date))
                continue;

            var clinicIntervals = vet.Clinic.WorkingHours
                .Where(w => w.DayOfWeek == date.DayOfWeek && !w.IsClosed && w.EndTime > w.StartTime)
                .ToList();

            if (clinicIntervals.Count == 0)
                continue;

            var vetSchedules = vet.Schedules
                .Where(s => s.DayOfWeek == date.DayOfWeek && s.IsWorking && s.EndTime > s.StartTime)
                .ToList();

            if (vetSchedules.Count == 0)
                continue;

            var vetAppts = activeAppointments.Where(a => a.VeterinarianId == vet.Id).ToList();
            var availableTimes = new List<string>();

            foreach (var cInt in clinicIntervals.OrderBy(c => c.StartTime))
            {
                var cursor = cInt.StartTime;
                while (cursor.AddMinutes(service.DurationMinutes) <= cInt.EndTime && cursor.AddMinutes(service.DurationMinutes) > cursor)
                {
                    var slotEnd = cursor.AddMinutes(service.DurationMinutes);
                    var slotStartDt = date.ToDateTime(cursor);
                    var slotEndDt = date.ToDateTime(slotEnd);

                    var fitsVetSchedule = vetSchedules.Any(vs => cursor >= vs.StartTime && slotEnd <= vs.EndTime);
                    var overlapsLeave = vet.Leaves.Any(l => slotStartDt < l.EndDateTime && slotEndDt > l.StartDateTime);
                    var overlapsAppointment = vetAppts.Any(a => slotStartDt < a.EndTime && slotEndDt > a.StartTime);

                    if (fitsVetSchedule && !overlapsLeave && !overlapsAppointment && slotStartDt >= earliestAllowed)
                    {
                        var formatted = cursor.ToString("HH:mm");
                        if (!availableTimes.Contains(formatted))
                            availableTimes.Add(formatted);
                    }

                    var next = cursor.AddMinutes(SlotStepMinutes);
                    if (next <= cursor) break;
                    cursor = next;
                }
            }

            var matchesSpecies = !string.IsNullOrWhiteSpace(petSpecies)
                && vet.VeterinarianSpecialties.Any(vs => vs.Specialty.MatchesSpecies(petSpecies));

            if (availableTimes.Count > 0)
            {
                result.Add(new AvailableVetSlotDto(
                    vet.Id,
                    vet.FullName,
                    vet.Title,
                    vet.ClinicId,
                    vet.Clinic.Name,
                    matchesSpecies,
                    vet.VeterinarianSpecialties.Select(x => x.Specialty.Name).OrderBy(x => x).ToList(),
                    availableTimes));
            }
        }

        // Hayvanın türüne uyan uzmanlığı olan hekimler üstte
        var ordered = result
            .OrderByDescending(r => r.MatchesPetSpeciesSpecialty)
            .ThenBy(r => r.ClinicName)
            .ThenBy(r => r.VeterinarianName)
            .ToList();

        return ServiceResult<List<AvailableVetSlotDto>>.Ok(ordered);
    }

    public async Task<List<AppointmentDto>> GetAppointmentsForCurrentUserAsync(
        AppointmentStatus? status = null,
        int? clinicId = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
            return [];

        var userId = _currentUser.UserId.Value;
        var query = BaseAppointmentQuery();

        if (_currentUser.IsInRole(RoleNames.Admin))
        {
            if (clinicId.HasValue)
                query = query.Where(a => a.ClinicId == clinicId.Value);
        }
        else if (_currentUser.IsInRole(RoleNames.ClinicManager))
        {
            var managedId = await _userDirectory.GetManagedClinicIdAsync(userId, ct);
            if (managedId.HasValue)
                query = query.Where(a => a.ClinicId == managedId.Value);
            else
                query = query.Where(a => a.Clinic.ManagerUserId == userId);
        }
        else if (_currentUser.IsInRole(RoleNames.Veterinarian))
        {
            query = query.Where(a => a.Veterinarian.UserId == userId);
        }
        else
        {
            query = query.Where(a => a.OwnerUserId == userId);
        }

        if (status.HasValue)
            query = query.Where(a => a.Status == status.Value);

        if (fromDate.HasValue)
        {
            var start = fromDate.Value.ToDateTime(TimeOnly.MinValue);
            query = query.Where(a => a.StartTime >= start);
        }

        if (toDate.HasValue)
        {
            var end = toDate.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
            query = query.Where(a => a.StartTime < end);
        }

        var list = await query.OrderByDescending(a => a.StartTime).ToListAsync(ct);
        var hideInternal = !_currentUser.IsInRole(RoleNames.Admin)
            && !_currentUser.IsInRole(RoleNames.ClinicManager)
            && !_currentUser.IsInRole(RoleNames.Veterinarian);

        return await MapAppointmentsAsync(list, hideInternal, ct);
    }

    public async Task<ServiceResult<AppointmentDto>> GetByIdAsync(int appointmentId, CancellationToken ct = default)
    {
        var exists = await _db.Appointments.AsNoTracking().AnyAsync(a => a.Id == appointmentId, ct);
        if (!exists)
            return ServiceResult<AppointmentDto>.NotFound("Randevu bulunamadı.");

        if (!await _authz.CanViewAppointmentAsync(appointmentId, ct))
            return ServiceResult<AppointmentDto>.Forbidden("Başka bir kullanıcıya ait randevuyu görüntüleyemezsiniz.");

        var appt = await BaseAppointmentQuery().FirstAsync(a => a.Id == appointmentId, ct);
        var canSeeInternal = await _authz.CanViewInternalNotesAsync(appointmentId, ct);
        var mapped = await MapAppointmentsAsync([appt], !canSeeInternal, ct);
        return ServiceResult<AppointmentDto>.Ok(mapped[0]);
    }

    public async Task<ServiceResult<AppointmentDto>> CreateAppointmentAsync(CreateAppointmentInput input, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
            return ServiceResult<AppointmentDto>.Forbidden();

        var pet = await _db.Pets.AsNoTracking().FirstOrDefaultAsync(p => p.Id == input.PetId, ct);
        if (pet is null)
            return ServiceResult<AppointmentDto>.NotFound("Seçilen evcil hayvan bulunamadı.");

        if (!_currentUser.IsInRole(RoleNames.Admin) && pet.OwnerUserId != _currentUser.UserId.Value)
            return ServiceResult<AppointmentDto>.Forbidden("Yalnızca kendi evcil hayvanınız için randevu oluşturabilirsiniz.");

        var service = await _db.MedicalServices.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == input.MedicalServiceId && s.IsActive, ct);
        if (service is null)
            return ServiceResult<AppointmentDto>.NotFound("Seçilen hizmet bulunamadı veya aktif değil.");

        // Sabit 15 dakikalık adım kontrolü
        if (input.StartTime.Minute % SlotStepMinutes != 0 || input.StartTime.Second != 0)
            return ServiceResult<AppointmentDto>.Fail($"Randevu saatleri {SlotStepMinutes} dakikalık sabit adımlarla (ör. 09:00, 09:15, 09:30) seçilmelidir.");

        var now = DateTime.Now;
        if (input.StartTime < now.AddHours(MinAdvanceHours))
            return ServiceResult<AppointmentDto>.Fail($"Randevular en erken {MinAdvanceHours} saat sonrası için oluşturulabilir.");

        if (input.StartTime.Date > now.Date.AddDays(MaxAdvanceDays))
            return ServiceResult<AppointmentDto>.Fail($"En fazla {MaxAdvanceDays} gün ilerisi için randevu alınabilir.");

        var date = DateOnly.FromDateTime(input.StartTime);
        var slotTime = TimeOnly.FromDateTime(input.StartTime);
        var endTimeDt = input.StartTime.AddMinutes(service.DurationMinutes);

        int chosenVetId;
        if (!input.VeterinarianId.HasValue || input.VeterinarianId.Value <= 0)
        {
            // "Fark Etmez" seçimi: hayvanın türüne uygun uzmanlığı olan ilk boş hekimi seç
            var availableRes = await GetAvailableSlotsAsync(service.Id, date, input.ClinicId, pet.Id, ct);
            if (!availableRes.Succeeded || availableRes.Data is null)
                return ServiceResult<AppointmentDto>.Fail(availableRes.Message);

            var timeStr = slotTime.ToString("HH:mm");
            var match = availableRes.Data.FirstOrDefault(v => v.AvailableTimes.Contains(timeStr));
            if (match is null)
                return ServiceResult<AppointmentDto>.Fail($"{date:dd.MM.yyyy} {timeStr} saatinde '{service.Name}' ({service.DurationMinutes} dk) hizmeti için müsait hekim bulunmamaktadır.");

            chosenVetId = match.VeterinarianId;
        }
        else
        {
            chosenVetId = input.VeterinarianId.Value;
        }

        // Seçilen hekim için detaylı müsaitlik ve çakışma doğrulaması (açıklayıcı Türkçe sebep döner)
        var validationError = await ValidateVeterinarianAvailabilityAsync(chosenVetId, service, input.StartTime, endTimeDt, ct);
        if (validationError is not null)
            return ServiceResult<AppointmentDto>.Fail(validationError);

        var vet = await _db.Veterinarians.AsNoTracking().FirstAsync(v => v.Id == chosenVetId, ct);
        var customPrice = await _db.ClinicServices.AsNoTracking()
            .Where(cs => cs.ClinicId == vet.ClinicId && cs.MedicalServiceId == service.Id)
            .Select(cs => cs.CustomPrice)
            .FirstOrDefaultAsync(ct);

        var appointment = new Appointment
        {
            ClinicId = vet.ClinicId,
            PetId = pet.Id,
            OwnerUserId = pet.OwnerUserId,
            VeterinarianId = vet.Id,
            MedicalServiceId = service.Id,
            StartTime = input.StartTime,
            EndTime = endTimeDt,
            DurationMinutes = service.DurationMinutes,
            SnapshotPrice = customPrice ?? service.BasePrice,
            Status = AppointmentStatus.Pending,
            Channel = input.Channel,
            OwnerNotes = string.IsNullOrWhiteSpace(input.OwnerNotes) ? null : input.OwnerNotes.Trim()
        };

        _db.Appointments.Add(appointment);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Create", "Appointment", appointment.Id.ToString(), $"{pet.Name} - {service.Name} ({input.Channel})", ct);

        return await GetByIdAsync(appointment.Id, ct) is { Succeeded: true, Data: not null } dtoRes
            ? ServiceResult<AppointmentDto>.Created(dtoRes.Data, "Randevunuz 'Bekliyor' durumunda oluşturuldu. Klinik/hekim onayından sonra kesinleşecektir.")
            : ServiceResult<AppointmentDto>.Fail("Randevu oluşturuldu ancak okunamadı.");
    }

    public async Task<ServiceResult> ApproveAsync(int appointmentId, CancellationToken ct = default)
    {
        if (!await _authz.CanDecideAppointmentAsync(appointmentId, ct))
            return ServiceResult.Forbidden("Bu randevuyu onaylama yetkiniz bulunmuyor.");

        var appt = await _db.Appointments.FirstOrDefaultAsync(a => a.Id == appointmentId, ct);
        if (appt is null)
            return ServiceResult.NotFound("Randevu bulunamadı.");

        if (!AppointmentStateMachine.CanTransition(appt.Status, AppointmentStatus.Approved))
            return ServiceResult.Fail($"'{AppointmentStateMachine.GetDisplayName(appt.Status)}' durumundaki randevu onaylanamaz.");

        var conflict = await _db.Appointments.AsNoTracking()
            .AnyAsync(a =>
                a.Id != appt.Id
                && a.VeterinarianId == appt.VeterinarianId
                && a.Status == AppointmentStatus.Approved
                && appt.StartTime < a.EndTime
                && appt.EndTime > a.StartTime, ct);

        if (conflict)
            return ServiceResult.Fail("Hekimin aynı zaman aralığında onaylanmış başka bir randevusu bulunuyor.");

        appt.Status = AppointmentStatus.Approved;
        appt.ApprovedAt = DateTime.UtcNow;
        appt.ApprovedByUserId = _currentUser.UserId;
        appt.RejectionReason = null;

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Approve", "Appointment", appt.Id.ToString(), null, ct);

        return ServiceResult.Ok("Randevu onaylandı.");
    }

    public async Task<ServiceResult> RejectAsync(int appointmentId, string rejectionReason, CancellationToken ct = default)
    {
        if (!await _authz.CanDecideAppointmentAsync(appointmentId, ct))
            return ServiceResult.Forbidden("Bu randevuyu reddetme yetkiniz bulunmuyor.");

        if (string.IsNullOrWhiteSpace(rejectionReason) || rejectionReason.Trim().Length < 3)
            return ServiceResult.Fail("Randevu reddedilirken geçerli bir red gerekçesi girilmesi zorunludur.");

        var appt = await _db.Appointments.FirstOrDefaultAsync(a => a.Id == appointmentId, ct);
        if (appt is null)
            return ServiceResult.NotFound("Randevu bulunamadı.");

        if (!AppointmentStateMachine.CanTransition(appt.Status, AppointmentStatus.Rejected))
            return ServiceResult.Fail($"'{AppointmentStateMachine.GetDisplayName(appt.Status)}' durumundaki randevu reddedilemez.");

        appt.Status = AppointmentStatus.Rejected;
        appt.RejectionReason = rejectionReason.Trim();

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Reject", "Appointment", appt.Id.ToString(), appt.RejectionReason, ct);

        return ServiceResult.Ok("Randevu reddedildi.");
    }

    public async Task<ServiceResult> CancelAsync(int appointmentId, CancellationToken ct = default)
    {
        if (!await _authz.CanCancelAppointmentAsync(appointmentId, ct))
            return ServiceResult.Forbidden("Bu randevuyu iptal etme yetkiniz bulunmuyor.");

        var appt = await _db.Appointments.FirstOrDefaultAsync(a => a.Id == appointmentId, ct);
        if (appt is null)
            return ServiceResult.NotFound("Randevu bulunamadı.");

        if (!AppointmentStateMachine.CanTransition(appt.Status, AppointmentStatus.Cancelled))
            return ServiceResult.Fail($"'{AppointmentStateMachine.GetDisplayName(appt.Status)}' durumundaki randevu iptal edilemez.");

        appt.Status = AppointmentStatus.Cancelled;
        appt.CancelledAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("Cancel", "Appointment", appt.Id.ToString(), null, ct);

        return ServiceResult.Ok("Randevu iptal edildi.");
    }

    public async Task<ServiceResult> DeleteAsync(int appointmentId, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(RoleNames.Admin))
            return ServiceResult.Forbidden();

        var appt = await _db.Appointments.FirstOrDefaultAsync(a => a.Id == appointmentId, ct);
        if (appt is null)
            return ServiceResult.NotFound("Randevu bulunamadı.");

        appt.DeletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("SoftDelete", "Appointment", appt.Id.ToString(), null, ct);

        return ServiceResult.Ok("Randevu kaydı arşivlenerek silindi.");
    }

    private async Task<string?> ValidateVeterinarianAvailabilityAsync(
        int veterinarianId,
        MedicalService service,
        DateTime startTime,
        DateTime endTime,
        CancellationToken ct)
    {
        var vet = await _db.Veterinarians
            .AsNoTracking()
            .Include(v => v.Clinic)
                .ThenInclude(c => c.WorkingHours)
            .Include(v => v.Clinic)
                .ThenInclude(c => c.ClosedDays)
            .Include(v => v.Clinic)
                .ThenInclude(c => c.ClinicServices)
            .Include(v => v.VeterinarianServices)
            .Include(v => v.Schedules)
            .Include(v => v.Leaves)
            .FirstOrDefaultAsync(v => v.Id == veterinarianId && v.IsActive, ct);

        if (vet is null)
            return "Seçilen veteriner hekim bulunamadı veya aktif görevde değil.";

        if (!vet.Clinic.IsActive)
            return "Hekimin bağlı olduğu klinik şu anda aktif değil.";

        if (!vet.VeterinarianServices.Any(vs => vs.MedicalServiceId == service.Id))
            return $"{vet.Title} {vet.FullName}, '{service.Name}' hizmetini vermemektedir.";

        if (!vet.Clinic.ClinicServices.Any(cs => cs.MedicalServiceId == service.Id && cs.IsActive))
            return $"{vet.Clinic.Name} bünyesinde '{service.Name}' hizmeti sunulmamaktadır.";

        var date = DateOnly.FromDateTime(startTime);
        var closedDay = vet.Clinic.ClosedDays.FirstOrDefault(cd => cd.Date == date);
        if (closedDay is not null)
            return $"{vet.Clinic.Name}, {date:dd.MM.yyyy} tarihinde kapalıdır ({closedDay.Reason}).";

        if (startTime.Date != endTime.Date)
            return "Randevu süresi aynı çalışma günü içinde tamamlanmalıdır.";

        var reqStart = TimeOnly.FromDateTime(startTime);
        var reqEnd = TimeOnly.FromDateTime(endTime);

        var clinicIntervals = vet.Clinic.WorkingHours
            .Where(w => w.DayOfWeek == startTime.DayOfWeek && !w.IsClosed)
            .ToList();

        if (!clinicIntervals.Any(w => reqStart >= w.StartTime && reqEnd <= w.EndTime))
            return $"Seçilen saat aralığı ({reqStart:HH:mm}–{reqEnd:HH:mm}), {vet.Clinic.Name} çalışma saatleri dışındadır.";

        var vetSchedules = vet.Schedules
            .Where(s => s.DayOfWeek == startTime.DayOfWeek && s.IsWorking)
            .ToList();

        if (!vetSchedules.Any(s => reqStart >= s.StartTime && reqEnd <= s.EndTime))
            return $"{vet.Title} {vet.FullName}, seçilen gün ve saat aralığında ({reqStart:HH:mm}–{reqEnd:HH:mm}) mesai dışındadır.";

        var overlappingLeave = vet.Leaves
            .FirstOrDefault(l => startTime < l.EndDateTime && endTime > l.StartDateTime);
        if (overlappingLeave is not null)
            return $"{vet.Title} {vet.FullName}, belirtilen tarihte izinlidir ({overlappingLeave.Reason}).";

        var conflictingAppt = await _db.Appointments
            .AsNoTracking()
            .Include(a => a.MedicalService)
            .FirstOrDefaultAsync(a =>
                a.VeterinarianId == veterinarianId
                && (a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.Approved)
                && startTime < a.EndTime
                && endTime > a.StartTime, ct);

        if (conflictingAppt is not null)
        {
            return $"Çakışma tespit edildi: {vet.Title} {vet.FullName} için {conflictingAppt.StartTime:HH:mm}–{conflictingAppt.EndTime:HH:mm} aralığında başka bir randevu ({AppointmentStateMachine.GetDisplayName(conflictingAppt.Status)}) bulunmaktadır. '{service.Name}' hizmeti {service.DurationMinutes} dakika sürdüğünden bu saat uygun değildir.";
        }

        return null;
    }

    private IQueryable<Appointment> BaseAppointmentQuery()
    {
        return _db.Appointments
            .AsNoTracking()
            .Include(a => a.Clinic)
            .Include(a => a.Pet)
            .Include(a => a.Veterinarian)
            .Include(a => a.MedicalService)
            .Include(a => a.ConsultationNote)
                .ThenInclude(cn => cn!.Revisions);
    }

    private async Task<List<AppointmentDto>> MapAppointmentsAsync(
        List<Appointment> appointments,
        bool hideInternalNotes,
        CancellationToken ct)
    {
        if (appointments.Count == 0)
            return [];

        var owners = await _userDirectory.GetUsersByIdsAsync(appointments.Select(a => a.OwnerUserId), ct);

        return appointments.Select(a =>
        {
            owners.TryGetValue(a.OwnerUserId, out var owner);

            ConsultationNoteDto? noteDto = null;
            if (a.ConsultationNote is not null && a.ConsultationNote.DeletedAt == null)
            {
                var cn = a.ConsultationNote;
                var revisions = hideInternalNotes
                    ? []
                    : cn.Revisions
                        .OrderByDescending(r => r.EditedAt)
                        .Select(r => new ConsultationRevisionDto(r.Id, r.EditedAt, r.ChangeSummary, r.PreviousSnapshotJson))
                        .ToList();

                noteDto = new ConsultationNoteDto(
                    cn.Id,
                    cn.AppointmentId,
                    cn.VeterinarianId,
                    $"{a.Veterinarian.Title} {a.Veterinarian.FullName}",
                    cn.ChiefComplaint,
                    cn.PhysicalExamFindings,
                    cn.Diagnosis,
                    cn.TreatmentApplied,
                    cn.Prescription,
                    cn.OwnerRecommendations,
                    hideInternalNotes ? null : cn.InternalNotes,
                    cn.RecordedWeightKg,
                    cn.CreatedAt,
                    cn.UpdatedAt,
                    revisions);
            }

            return new AppointmentDto(
                a.Id,
                a.ClinicId,
                a.Clinic.Name,
                a.PetId,
                a.Pet.Name,
                a.Pet.Species,
                a.Pet.Breed,
                a.OwnerUserId,
                owner?.FullName ?? "Üye",
                owner?.Email ?? string.Empty,
                a.VeterinarianId,
                a.Veterinarian.FullName,
                a.Veterinarian.Title,
                a.MedicalServiceId,
                a.MedicalService.Name,
                a.StartTime,
                a.EndTime,
                a.DurationMinutes,
                a.SnapshotPrice,
                a.Status,
                AppointmentStateMachine.GetDisplayName(a.Status),
                AppointmentStateMachine.GetBadgeColor(a.Status),
                a.Channel,
                AppointmentStateMachine.GetChannelName(a.Channel),
                a.OwnerNotes,
                a.RejectionReason,
                noteDto is not null,
                noteDto);
        }).ToList();
    }
}
