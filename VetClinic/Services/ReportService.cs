using VetClinic.Data;
using Microsoft.EntityFrameworkCore;
using VetClinic.Services;
using VetClinic.DTOs;
using VetClinic.Models;

namespace VetClinic.Services;

public interface IReportService
{
    Task<ServiceResult<RevenueReportResponseDto>> GetServiceRevenueReportAsync(
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        int? clinicId = null,
        CancellationToken ct = default);

    Task<DashboardSummaryDto> GetDashboardSummaryAsync(int? clinicId = null, CancellationToken ct = default);
}

public class ReportService : IReportService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IUserDirectoryService _userDirectory;

    public ReportService(
        AppDbContext db,
        ICurrentUserService currentUser,
        IUserDirectoryService userDirectory)
    {
        _db = db;
        _currentUser = currentUser;
        _userDirectory = userDirectory;
    }

    public async Task<ServiceResult<RevenueReportResponseDto>> GetServiceRevenueReportAsync(
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        int? clinicId = null,
        CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(RoleNames.Admin) && !_currentUser.IsInRole(RoleNames.ClinicManager))
            return ServiceResult<RevenueReportResponseDto>.Forbidden("Ciro ve performans raporlarına yalnızca yönetim erişebilir.");

        var resolvedStart = startDate ?? DateOnly.FromDateTime(DateTime.Today.AddDays(-30));
        var resolvedEnd = endDate ?? DateOnly.FromDateTime(DateTime.Today.AddDays(30));

        if (resolvedEnd < resolvedStart)
            return ServiceResult<RevenueReportResponseDto>.Fail("Bitiş tarihi başlangıç tarihinden önce olamaz.");

        int? effectiveClinicId = clinicId;
        if (_currentUser.IsInRole(RoleNames.ClinicManager) && !_currentUser.IsInRole(RoleNames.Admin) && _currentUser.UserId.HasValue)
        {
            effectiveClinicId = await _userDirectory.GetManagedClinicIdAsync(_currentUser.UserId.Value, ct);
        }

        var startDt = resolvedStart.ToDateTime(TimeOnly.MinValue);
        var endDt = resolvedEnd.AddDays(1).ToDateTime(TimeOnly.MinValue);

        var apptQuery = _db.Appointments
            .AsNoTracking()
            .Where(a => a.StartTime >= startDt && a.StartTime < endDt);

        if (effectiveClinicId.HasValue && effectiveClinicId.Value > 0)
            apptQuery = apptQuery.Where(a => a.ClinicId == effectiveClinicId.Value);

        // LINQ sorgusu ile hizmet türüne göre randevu sayısı ve ciro raporu
        var byService = await apptQuery
            .GroupBy(a => new
            {
                a.MedicalServiceId,
                a.MedicalService.Name,
                a.MedicalService.Category
            })
            .Select(g => new
            {
                g.Key.MedicalServiceId,
                g.Key.Name,
                g.Key.Category,
                Total = g.Count(),
                ApprovedCount = g.Count(x => x.Status == AppointmentStatus.Approved),
                CompletedCount = g.Count(x => x.Status == AppointmentStatus.Completed),
                PendingCount = g.Count(x => x.Status == AppointmentStatus.Pending),
                ApprovedRev = g.Where(x => x.Status == AppointmentStatus.Approved).Sum(x => (decimal?)x.SnapshotPrice) ?? 0m,
                CompletedRev = g.Where(x => x.Status == AppointmentStatus.Completed).Sum(x => (decimal?)x.SnapshotPrice) ?? 0m
            })
            .OrderByDescending(x => x.ApprovedRev + x.CompletedRev)
            .ThenByDescending(x => x.Total)
            .ToListAsync(ct);

        var serviceDtos = byService
            .Select(x => new ServiceRevenueItemDto(
                x.MedicalServiceId,
                x.Name,
                x.Category,
                x.Total,
                x.ApprovedCount,
                x.CompletedCount,
                x.PendingCount,
                x.ApprovedRev,
                x.CompletedRev,
                x.ApprovedRev + x.CompletedRev))
            .ToList();

        // Hekim bazlı ciro yalnız Admin rolüne döner
        IReadOnlyList<VetRevenueItemDto>? vetDtos = null;
        if (_currentUser.IsInRole(RoleNames.Admin))
        {
            var byVetRaw = await apptQuery
                .Where(a => a.Status == AppointmentStatus.Approved || a.Status == AppointmentStatus.Completed)
                .GroupBy(a => new
                {
                    a.VeterinarianId,
                    a.Veterinarian.Title,
                    a.Veterinarian.FullName,
                    ClinicName = a.Clinic.Name
                })
                .Select(g => new
                {
                    g.Key.VeterinarianId,
                    g.Key.Title,
                    g.Key.FullName,
                    g.Key.ClinicName,
                    CompletedCount = g.Count(x => x.Status == AppointmentStatus.Completed),
                    ApprovedCount = g.Count(x => x.Status == AppointmentStatus.Approved),
                    TotalRev = g.Sum(x => (decimal?)x.SnapshotPrice) ?? 0m
                })
                .OrderByDescending(x => x.TotalRev)
                .ToListAsync(ct);

            vetDtos = byVetRaw
                .Select(x => new VetRevenueItemDto(
                    x.VeterinarianId,
                    $"{x.Title} {x.FullName}",
                    x.ClinicName,
                    x.CompletedCount,
                    x.ApprovedCount,
                    x.TotalRev))
                .ToList();
        }

        var totalAppts = await apptQuery.CountAsync(ct);
        var totalCompletedRev = serviceDtos.Sum(x => x.CompletedRevenue);
        var totalApprovedRev = serviceDtos.Sum(x => x.ApprovedRevenue);

        return ServiceResult<RevenueReportResponseDto>.Ok(new RevenueReportResponseDto(
            resolvedStart,
            resolvedEnd,
            effectiveClinicId,
            totalAppts,
            totalApprovedRev + totalCompletedRev,
            totalCompletedRev,
            totalApprovedRev,
            serviceDtos,
            vetDtos));
    }

    public async Task<DashboardSummaryDto> GetDashboardSummaryAsync(int? clinicId = null, CancellationToken ct = default)
    {
        var clinicsCount = await _db.Clinics.AsNoTracking().CountAsync(c => c.IsActive, ct);

        var vetsQuery = _db.Veterinarians.AsNoTracking().Where(v => v.IsActive);
        var apptsQuery = _db.Appointments.AsNoTracking();

        if (clinicId.HasValue && clinicId.Value > 0)
        {
            vetsQuery = vetsQuery.Where(v => v.ClinicId == clinicId.Value);
            apptsQuery = apptsQuery.Where(a => a.ClinicId == clinicId.Value);
        }

        var vetsCount = await vetsQuery.CountAsync(ct);
        var petsCount = await _db.Pets.AsNoTracking().CountAsync(ct);
        var apptsCount = await apptsQuery.CountAsync(ct);
        var pendingCount = await apptsQuery.CountAsync(a => a.Status == AppointmentStatus.Pending, ct);

        var today = DateOnly.FromDateTime(DateTime.Today);
        var horizon = today.AddDays(30);
        var upcomingVaccines = await _db.PetVaccinations.AsNoTracking()
            .CountAsync(v => v.NextDoseDate.HasValue && v.NextDoseDate.Value >= today && v.NextDoseDate.Value <= horizon, ct);

        var monthStart = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var monthRevenue = await apptsQuery
            .Where(a => a.StartTime >= monthStart && (a.Status == AppointmentStatus.Approved || a.Status == AppointmentStatus.Completed))
            .SumAsync(a => (decimal?)a.SnapshotPrice, ct) ?? 0m;

        return new DashboardSummaryDto(
            clinicsCount,
            vetsCount,
            petsCount,
            apptsCount,
            pendingCount,
            upcomingVaccines,
            monthRevenue);
    }
}
