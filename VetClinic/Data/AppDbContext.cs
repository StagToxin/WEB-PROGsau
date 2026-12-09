using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VetClinic.Models;

namespace VetClinic.Data;

public class AppDbContext : IdentityDbContext<AppUser, AppRole, int>
{
    private readonly Services.ICurrentUserService? _currentUser;

    public AppDbContext(
        DbContextOptions<AppDbContext> options,
        Services.ICurrentUserService? currentUser = null)
        : base(options)
    {
        _currentUser = currentUser;
    }

    public DbSet<Clinic> Clinics => Set<Clinic>();
    public DbSet<ClinicWorkingHour> ClinicWorkingHours => Set<ClinicWorkingHour>();
    public DbSet<ClinicClosedDay> ClinicClosedDays => Set<ClinicClosedDay>();
    public DbSet<MedicalService> MedicalServices => Set<MedicalService>();
    public DbSet<ClinicService> ClinicServices => Set<ClinicService>();
    public DbSet<Specialty> Specialties => Set<Specialty>();
    public DbSet<Veterinarian> Veterinarians => Set<Veterinarian>();
    public DbSet<VeterinarianSpecialty> VeterinarianSpecialties => Set<VeterinarianSpecialty>();
    public DbSet<VeterinarianService> VeterinarianServices => Set<VeterinarianService>();
    public DbSet<VeterinarianSchedule> VeterinarianSchedules => Set<VeterinarianSchedule>();
    public DbSet<VeterinarianLeave> VeterinarianLeaves => Set<VeterinarianLeave>();
    public DbSet<Pet> Pets => Set<Pet>();
    public DbSet<PetWeightLog> PetWeightLogs => Set<PetWeightLog>();
    public DbSet<VaccineCatalogItem> VaccineCatalogItems => Set<VaccineCatalogItem>();
    public DbSet<PetVaccination> PetVaccinations => Set<PetVaccination>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<ConsultationNote> ConsultationNotes => Set<ConsultationNote>();
    public DbSet<ConsultationNoteRevision> ConsultationNoteRevisions => Set<ConsultationNoteRevision>();
    public DbSet<PersonalAccessToken> PersonalAccessTokens => Set<PersonalAccessToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Soft delete global query filters
        builder.Entity<Clinic>().HasQueryFilter(e => e.DeletedAt == null);
        builder.Entity<MedicalService>().HasQueryFilter(e => e.DeletedAt == null);
        builder.Entity<Specialty>().HasQueryFilter(e => e.DeletedAt == null);
        builder.Entity<Veterinarian>().HasQueryFilter(e => e.DeletedAt == null);
        builder.Entity<Pet>().HasQueryFilter(e => e.DeletedAt == null);
        builder.Entity<VaccineCatalogItem>().HasQueryFilter(e => e.DeletedAt == null);
        builder.Entity<PetVaccination>().HasQueryFilter(e => e.DeletedAt == null);
        builder.Entity<Appointment>().HasQueryFilter(e => e.DeletedAt == null);
        builder.Entity<ConsultationNote>().HasQueryFilter(e => e.DeletedAt == null);

        // Matching query filters on child/join entities so EF Core navigations stay consistent
        builder.Entity<ClinicWorkingHour>().HasQueryFilter(e => e.Clinic.DeletedAt == null);
        builder.Entity<ClinicClosedDay>().HasQueryFilter(e => e.Clinic.DeletedAt == null);
        builder.Entity<ClinicService>().HasQueryFilter(e => e.Clinic.DeletedAt == null && e.MedicalService.DeletedAt == null);
        builder.Entity<VeterinarianSpecialty>().HasQueryFilter(e => e.Veterinarian.DeletedAt == null && e.Specialty.DeletedAt == null);
        builder.Entity<VeterinarianService>().HasQueryFilter(e => e.Veterinarian.DeletedAt == null && e.MedicalService.DeletedAt == null);
        builder.Entity<VeterinarianSchedule>().HasQueryFilter(e => e.Veterinarian.DeletedAt == null);
        builder.Entity<VeterinarianLeave>().HasQueryFilter(e => e.Veterinarian.DeletedAt == null);
        builder.Entity<PetWeightLog>().HasQueryFilter(e => e.Pet.DeletedAt == null);
        builder.Entity<ConsultationNoteRevision>().HasQueryFilter(e => e.ConsultationNote.DeletedAt == null);

        // Clinic configuration
        builder.Entity<Clinic>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(150).IsRequired();
            e.Property(x => x.City).HasMaxLength(80).IsRequired();
            e.Property(x => x.District).HasMaxLength(80).IsRequired();
            e.Property(x => x.Address).HasMaxLength(350).IsRequired();
            e.Property(x => x.Phone).HasMaxLength(30).IsRequired();
            e.Property(x => x.Email).HasMaxLength(150).IsRequired();
            e.Property(x => x.TimeZoneId).HasMaxLength(64).IsRequired();
        });

        builder.Entity<ClinicWorkingHour>(e =>
        {
            e.HasOne(x => x.Clinic)
                .WithMany(x => x.WorkingHours)
                .HasForeignKey(x => x.ClinicId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ClinicClosedDay>(e =>
        {
            e.Property(x => x.Reason).HasMaxLength(200).IsRequired();
            e.HasOne(x => x.Clinic)
                .WithMany(x => x.ClosedDays)
                .HasForeignKey(x => x.ClinicId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // MedicalService & ClinicService M2M
        builder.Entity<MedicalService>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(150).IsRequired();
            e.Property(x => x.Category).HasMaxLength(80).IsRequired();
            e.Property(x => x.BasePrice).HasPrecision(18, 2);
        });

        builder.Entity<ClinicService>(e =>
        {
            e.HasKey(x => new { x.ClinicId, x.MedicalServiceId });
            e.Property(x => x.CustomPrice).HasPrecision(18, 2);
            e.HasOne(x => x.Clinic)
                .WithMany(x => x.ClinicServices)
                .HasForeignKey(x => x.ClinicId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.MedicalService)
                .WithMany(x => x.ClinicServices)
                .HasForeignKey(x => x.MedicalServiceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Specialty>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.TargetSpeciesCsv).HasMaxLength(250);
        });

        // Veterinarian & M2M joins
        builder.Entity<Veterinarian>(e =>
        {
            e.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            e.Property(x => x.Title).HasMaxLength(60).IsRequired();
            e.Property(x => x.LicenseNumber).HasMaxLength(60).IsRequired();
            e.Property(x => x.Phone).HasMaxLength(30);
            e.Property(x => x.Email).HasMaxLength(150).IsRequired();
            e.HasIndex(x => x.UserId);
            e.HasOne(x => x.Clinic)
                .WithMany(x => x.Veterinarians)
                .HasForeignKey(x => x.ClinicId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<VeterinarianSpecialty>(e =>
        {
            e.HasKey(x => new { x.VeterinarianId, x.SpecialtyId });
            e.HasOne(x => x.Veterinarian)
                .WithMany(x => x.VeterinarianSpecialties)
                .HasForeignKey(x => x.VeterinarianId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Specialty)
                .WithMany(x => x.VeterinarianSpecialties)
                .HasForeignKey(x => x.SpecialtyId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<VeterinarianService>(e =>
        {
            e.HasKey(x => new { x.VeterinarianId, x.MedicalServiceId });
            e.HasOne(x => x.Veterinarian)
                .WithMany(x => x.VeterinarianServices)
                .HasForeignKey(x => x.VeterinarianId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.MedicalService)
                .WithMany(x => x.VeterinarianServices)
                .HasForeignKey(x => x.MedicalServiceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<VeterinarianSchedule>(e =>
        {
            e.HasOne(x => x.Veterinarian)
                .WithMany(x => x.Schedules)
                .HasForeignKey(x => x.VeterinarianId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<VeterinarianLeave>(e =>
        {
            e.Property(x => x.Reason).HasMaxLength(250).IsRequired();
            e.HasOne(x => x.Veterinarian)
                .WithMany(x => x.Leaves)
                .HasForeignKey(x => x.VeterinarianId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Pet & Weight logs
        builder.Entity<Pet>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Species).HasMaxLength(60).IsRequired();
            e.Property(x => x.Breed).HasMaxLength(100).IsRequired();
            e.Property(x => x.Gender).HasMaxLength(30).IsRequired();
            e.Property(x => x.MicrochipNumber).HasMaxLength(60);
            e.Property(x => x.CurrentWeightKg).HasPrecision(8, 2);
            e.HasIndex(x => x.OwnerUserId);
        });

        builder.Entity<PetWeightLog>(e =>
        {
            e.Property(x => x.WeightKg).HasPrecision(8, 2);
            e.Property(x => x.Note).HasMaxLength(250);
            e.HasOne(x => x.Pet)
                .WithMany(x => x.WeightLogs)
                .HasForeignKey(x => x.PetId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Vaccines
        builder.Entity<VaccineCatalogItem>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(150).IsRequired();
            e.Property(x => x.TargetSpecies).HasMaxLength(60).IsRequired();
        });

        builder.Entity<PetVaccination>(e =>
        {
            e.Property(x => x.VaccineName).HasMaxLength(150).IsRequired();
            e.Property(x => x.BatchNumber).HasMaxLength(80);
            e.HasOne(x => x.Pet)
                .WithMany(x => x.Vaccinations)
                .HasForeignKey(x => x.PetId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.VaccineCatalogItem)
                .WithMany(x => x.PetVaccinations)
                .HasForeignKey(x => x.VaccineCatalogItemId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Appointment)
                .WithMany(x => x.LinkedVaccinations)
                .HasForeignKey(x => x.AppointmentId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Appointments & Consultation Notes
        builder.Entity<Appointment>(e =>
        {
            e.Property(x => x.SnapshotPrice).HasPrecision(18, 2);
            e.Property(x => x.OwnerNotes).HasMaxLength(1000);
            e.Property(x => x.RejectionReason).HasMaxLength(500);
            e.HasIndex(x => new { x.VeterinarianId, x.StartTime });
            e.HasIndex(x => x.OwnerUserId);

            e.HasOne(x => x.Clinic)
                .WithMany(x => x.Appointments)
                .HasForeignKey(x => x.ClinicId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Pet)
                .WithMany(x => x.Appointments)
                .HasForeignKey(x => x.PetId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Veterinarian)
                .WithMany(x => x.Appointments)
                .HasForeignKey(x => x.VeterinarianId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.MedicalService)
                .WithMany(x => x.Appointments)
                .HasForeignKey(x => x.MedicalServiceId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ConsultationNote>(e =>
        {
            e.Property(x => x.ChiefComplaint).HasMaxLength(1000).IsRequired();
            e.Property(x => x.PhysicalExamFindings).HasMaxLength(2000).IsRequired();
            e.Property(x => x.Diagnosis).HasMaxLength(1000).IsRequired();
            e.Property(x => x.TreatmentApplied).HasMaxLength(2000).IsRequired();
            e.Property(x => x.RecordedWeightKg).HasPrecision(8, 2);
            e.HasIndex(x => x.AppointmentId).IsUnique();

            e.HasOne(x => x.Appointment)
                .WithOne(x => x.ConsultationNote)
                .HasForeignKey<ConsultationNote>(x => x.AppointmentId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Veterinarian)
                .WithMany()
                .HasForeignKey(x => x.VeterinarianId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ConsultationNoteRevision>(e =>
        {
            e.HasOne(x => x.ConsultationNote)
                .WithMany(x => x.Revisions)
                .HasForeignKey(x => x.ConsultationNoteId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // PersonalAccessToken & AuditLog
        builder.Entity<PersonalAccessToken>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.TokenPrefix).HasMaxLength(20).IsRequired();
            e.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => x.UserId);
        });

        builder.Entity<AuditLog>(e =>
        {
            e.Property(x => x.Action).HasMaxLength(120).IsRequired();
            e.Property(x => x.EntityName).HasMaxLength(120).IsRequired();
            e.Property(x => x.EntityId).HasMaxLength(64);
            e.Property(x => x.UserEmail).HasMaxLength(150);
            e.Property(x => x.IpAddress).HasMaxLength(64);
            e.HasIndex(x => x.CreatedAt);
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var userId = _currentUser?.UserId;

        foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.CreatedAt == default)
                    entry.Entity.CreatedAt = now;
                entry.Entity.CreatedByUserId ??= userId;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
                entry.Entity.UpdatedByUserId = userId;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
