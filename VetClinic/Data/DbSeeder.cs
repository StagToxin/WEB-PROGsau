using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using VetClinic.Models;
using VetClinic.Data;

namespace VetClinic.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

        await db.Database.MigrateAsync();

        // 1. Roller
        var roleDescriptions = new Dictionary<string, string>
        {
            [RoleNames.Admin] = "Sistem yöneticisi (tüm klinikler ve modüller)",
            [RoleNames.ClinicManager] = "Klinik yöneticisi (kendi kliniğinin hekim, hizmet ve randevu yönetimi)",
            [RoleNames.Veterinarian] = "Veteriner hekim (randevu onay/red, muayene notu, aşı ve hasta takibi)",
            [RoleNames.Member] = "Hayvan sahibi üye (evcil hayvan, aşı ve randevu işlemleri)"
        };

        foreach (var (roleName, desc) in roleDescriptions)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                await roleManager.CreateAsync(new AppRole(roleName, desc));
            }
        }

        // 2. Admin Hesapları (PDF Şartı: ogrencinumarasi@sakarya.edu.tr / Şifre: sau)
        // Not: "sau" şifresi yalnızca seed aşamasında doğrudan hashlenerek atanır; normal üyeliklerde güçlü şifre kuralı geçerlidir.
        var adminSeeds = new (string Email, string FullName, string Phone)[]
        {
            ("B241200013@sakarya.edu.tr", "Necati Uğur Şirin (Sistem Yöneticisi)", "0532 000 0013"),
            ("B241200052@sakarya.edu.tr", "Yusuf Serdar Çetin (Sistem Yöneticisi)", "0532 000 0052")
        };

        foreach (var (adminEmail, adminFullName, adminPhone) in adminSeeds)
        {
            var adminUser = await userManager.FindByEmailAsync(adminEmail);
            if (adminUser is null)
            {
                adminUser = new AppUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    FullName = adminFullName,
                    PhoneNumber = adminPhone,
                    EmailConfirmed = true,
                    TwoFactorEnabled = false,
                    IsActive = true
                };
                adminUser.PasswordHash = userManager.PasswordHasher.HashPassword(adminUser, "sau");
                var adminResult = await userManager.CreateAsync(adminUser);
                if (adminResult.Succeeded)
                {
                    await userManager.AddToRoleAsync(adminUser, RoleNames.Admin);
                }
            }
            else if (!await userManager.IsInRoleAsync(adminUser, RoleNames.Admin))
            {
                await userManager.AddToRoleAsync(adminUser, RoleNames.Admin);
            }
        }

        if (await db.Clinics.IgnoreQueryFilters().AnyAsync())
        {
            return;
        }

        logger.LogInformation("Demo verileri oluşturuluyor...");

        // 3. Klinikler (3 klinik, çoklu günlük çalışma aralığı + kapalı gün)
        var serdivanClinic = new Clinic
        {
            Name = "PatiKlinik Serdivan Merkez",
            City = "Sakarya",
            District = "Serdivan",
            Address = "Kemalpaşa Mah. Üniversite Cad. No:42 Serdivan/Sakarya",
            Phone = "0264 211 10 10",
            Email = "serdivan@patiklinik.com",
            Description = "Küçük hayvan, cerrahi ve dahiliye birimlerini barındıran tam donanımlı merkez veteriner polikliniği.",
            IsActive = true
        };

        var adapazariClinic = new Clinic
        {
            Name = "PatiKlinik Adapazarı Şubesi",
            City = "Sakarya",
            District = "Adapazarı",
            Address = "Cumhuriyet Mah. Çark Cad. No:118 Adapazarı/Sakarya",
            Phone = "0264 277 20 20",
            Email = "adapazari@patiklinik.com",
            Description = "Aşı takibi, ağız-diş sağlığı, dermatoloji ve tıraş-bakım hizmetleri sunan şehir içi klinik.",
            IsActive = true
        };

        var sapancaClinic = new Clinic
        {
            Name = "PatiKlinik Sapanca Doğa",
            City = "Sakarya",
            District = "Sapanca",
            Address = "Kırkpınar Hasanpaşa Mah. Sahil Yolu No:15 Sapanca/Sakarya",
            Phone = "0264 582 30 30",
            Email = "sapanca@patiklinik.com",
            Description = "Evcil ve egzotik hayvan sağlığı, koruyucu hekimlik ve rehabilitasyon merkezi.",
            IsActive = true
        };

        db.Clinics.AddRange(serdivanClinic, adapazariClinic, sapancaClinic);
        await db.SaveChangesAsync();

        // Klinik Yöneticisi Hesabı (Serdivan Merkez kliniği ile sınırlı yetki)
        var managerUser = await EnsureUserAsync(
            userManager,
            "yonetici@patiklinik.com",
            "Klinik123!",
            "Selçuk Karaca",
            "0533 410 54 01",
            RoleNames.ClinicManager,
            serdivanClinic.Id);
        serdivanClinic.ManagerUserId = managerUser.Id;

        // Her kliniğe günde iki çalışma aralığı (09:00-12:30, 13:30-18:30), Cumartesi 09:30-15:00, Pazar kapalı
        foreach (var clinic in new[] { serdivanClinic, adapazariClinic, sapancaClinic })
        {
            foreach (var day in new[]
                     {
                         DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
                         DayOfWeek.Thursday, DayOfWeek.Friday
                     })
            {
                db.ClinicWorkingHours.AddRange(
                    new ClinicWorkingHour
                    {
                        ClinicId = clinic.Id,
                        DayOfWeek = day,
                        StartTime = new TimeOnly(9, 0),
                        EndTime = new TimeOnly(12, 30),
                        IsClosed = false
                    },
                    new ClinicWorkingHour
                    {
                        ClinicId = clinic.Id,
                        DayOfWeek = day,
                        StartTime = new TimeOnly(13, 30),
                        EndTime = new TimeOnly(18, 30),
                        IsClosed = false
                    });
            }

            db.ClinicWorkingHours.Add(new ClinicWorkingHour
            {
                ClinicId = clinic.Id,
                DayOfWeek = DayOfWeek.Saturday,
                StartTime = new TimeOnly(9, 30),
                EndTime = new TimeOnly(15, 0),
                IsClosed = false
            });

            db.ClinicWorkingHours.Add(new ClinicWorkingHour
            {
                ClinicId = clinic.Id,
                DayOfWeek = DayOfWeek.Sunday,
                StartTime = new TimeOnly(0, 0),
                EndTime = new TimeOnly(0, 0),
                IsClosed = true
            });
        }

        db.ClinicClosedDays.Add(new ClinicClosedDay
        {
            ClinicId = serdivanClinic.Id,
            Date = new DateOnly(2027, 1, 1),
            Reason = "Yılbaşı Resmi Tatili"
        });

        // 4. Uzmanlık Alanları
        var spSmallAnimal = new Specialty
        {
            Name = "Küçük Hayvan Hekimliği",
            Description = "Kedi ve köpeklerde genel dahiliye ve koruyucu hekimlik.",
            TargetSpeciesCsv = "Kedi,Köpek"
        };
        var spSurgery = new Specialty
        {
            Name = "Cerrahi ve Ortopedi",
            Description = "Yumuşak doku cerrahisi, kısırlaştırma ve ortopedik operasyonlar.",
            TargetSpeciesCsv = "Kedi,Köpek"
        };
        var spDermatology = new Specialty
        {
            Name = "Dermatoloji",
            Description = "Deri, tüy, alerji ve kulak hastalıkları tanı ve tedavisi.",
            TargetSpeciesCsv = "Kedi,Köpek,Kemirgen"
        };
        var spExotic = new Specialty
        {
            Name = "Egzotik ve Kanatlı Hayvanlar",
            Description = "Kuş, kemirgen, sürüngen ve egzotik türlerin muayene ve bakımı.",
            TargetSpeciesCsv = "Kuş,Kemirgen,Sürüngen,Egzotik"
        };
        var spDental = new Specialty
        {
            Name = "Ağız ve Diş Sağlığı",
            Description = "Diş taşı temizliği, periodontal tedavi ve ağız cerrahisi.",
            TargetSpeciesCsv = "Kedi,Köpek"
        };

        db.Specialties.AddRange(spSmallAnimal, spSurgery, spDermatology, spExotic, spDental);

        // 5. Hizmetler (Süre + Ücret)
        var srvExam = new MedicalService
        {
            Name = "Genel Muayene",
            Category = "Muayene",
            Description = "Kapsamlı fiziksel kontrol, ateş, kalp-akciğer oskültasyonu ve genel sağlık değerlendirmesi.",
            DurationMinutes = 30,
            BasePrice = 650m
        };
        var srvVaccineCombo = new MedicalService
        {
            Name = "Karma Aşı Uygulaması",
            Category = "Aşı",
            Description = "Ön sağlık kontrolü eşliğinde kedi veya köpek karma aşı uygulaması.",
            DurationMinutes = 15,
            BasePrice = 850m
        };
        var srvVaccineRabies = new MedicalService
        {
            Name = "Kuduz Aşısı",
            Category = "Aşı",
            Description = "Yıllık zorunlu kuduz aşısı uygulaması ve dijital aşı karnesi kaydı.",
            DurationMinutes = 15,
            BasePrice = 600m
        };
        var srvNeuter = new MedicalService
        {
            Name = "Kısırlaştırma Operasyonu",
            Category = "Cerrahi",
            Description = "Genel anestezi altında steril kısırlaştırma cerrahisi ve operasyon sonrası kontrol.",
            DurationMinutes = 90,
            BasePrice = 4500m
        };
        var srvDental = new MedicalService
        {
            Name = "Ultrasonik Diş Taşı Temizliği",
            Category = "Diş Sağlığı",
            Description = "Ultrasonik detartraj ve polisaj ile ağız hijyeni uygulaması.",
            DurationMinutes = 45,
            BasePrice = 2200m
        };
        var srvGrooming = new MedicalService
        {
            Name = "Tıraş ve Tüy Bakımı",
            Category = "Bakım",
            Description = "Hijyenik makas/makine tıraşı, tırnak kesimi ve kulak temizliği.",
            DurationMinutes = 60,
            BasePrice = 950m
        };
        var srvExoticExam = new MedicalService
        {
            Name = "Egzotik ve Kanatlı Muayenesi",
            Category = "Muayene",
            Description = "Kuş, kemirgen ve sürüngenler için türe özgü uzman muayenesi.",
            DurationMinutes = 30,
            BasePrice = 800m
        };

        var allServices = new[] { srvExam, srvVaccineCombo, srvVaccineRabies, srvNeuter, srvDental, srvGrooming, srvExoticExam };
        db.MedicalServices.AddRange(allServices);
        await db.SaveChangesAsync();

        foreach (var clinic in new[] { serdivanClinic, adapazariClinic, sapancaClinic })
        {
            foreach (var srv in allServices)
            {
                db.ClinicServices.Add(new ClinicService
                {
                    ClinicId = clinic.Id,
                    MedicalServiceId = srv.Id,
                    IsActive = true
                });
            }
        }

        // 6. Veteriner Hekimler
        var vetUser1 = await EnsureUserAsync(userManager, "elif.kaya@patiklinik.com", "Hekim123!", "Uzm. Vet. Hek. Elif Kaya", "0535 111 22 33", RoleNames.Veterinarian);
        var vetUser2 = await EnsureUserAsync(userManager, "burak.demir@patiklinik.com", "Hekim123!", "Op. Vet. Hek. Burak Demir", "0535 222 33 44", RoleNames.Veterinarian);
        var vetUser3 = await EnsureUserAsync(userManager, "zeynep.arslan@patiklinik.com", "Hekim123!", "Uzm. Vet. Hek. Zeynep Arslan", "0535 333 44 55", RoleNames.Veterinarian);
        var vetUser4 = await EnsureUserAsync(userManager, "murat.celik@patiklinik.com", "Hekim123!", "Vet. Hek. Murat Çelik", "0535 444 55 66", RoleNames.Veterinarian);

        var vet1 = new Veterinarian
        {
            UserId = vetUser1.Id,
            ClinicId = serdivanClinic.Id,
            FullName = "Elif Kaya",
            Title = "Uzm. Vet. Hek.",
            LicenseNumber = "SAK-VET-2018-104",
            Email = "elif.kaya@patiklinik.com",
            Phone = "0535 111 22 33",
            YearsOfExperience = 8,
            Biography = "Ankara Üniversitesi Veteriner Fakültesi mezunu. Küçük hayvan iç hastalıkları ve dermatoloji alanında uzman."
        };

        var vet2 = new Veterinarian
        {
            UserId = vetUser2.Id,
            ClinicId = serdivanClinic.Id,
            FullName = "Burak Demir",
            Title = "Op. Vet. Hek.",
            LicenseNumber = "SAK-VET-2016-089",
            Email = "burak.demir@patiklinik.com",
            Phone = "0535 222 33 44",
            YearsOfExperience = 10,
            Biography = "Yumuşak doku cerrahisi, kısırlaştırma operasyonları ve veteriner diş hekimliği alanında 10 yıllık klinik deneyim."
        };

        var vet3 = new Veterinarian
        {
            UserId = vetUser3.Id,
            ClinicId = adapazariClinic.Id,
            FullName = "Zeynep Arslan",
            Title = "Uzm. Vet. Hek.",
            LicenseNumber = "SAK-VET-2020-152",
            Email = "zeynep.arslan@patiklinik.com",
            Phone = "0535 333 44 55",
            YearsOfExperience = 6,
            Biography = "Kanatlı, kemirgen ve egzotik hayvan hastalıkları ile dermatolojik vakalar üzerine çalışmaktadır."
        };

        var vet4 = new Veterinarian
        {
            UserId = vetUser4.Id,
            ClinicId = sapancaClinic.Id,
            FullName = "Murat Çelik",
            Title = "Vet. Hek.",
            LicenseNumber = "SAK-VET-2021-198",
            Email = "murat.celik@patiklinik.com",
            Phone = "0535 444 55 66",
            YearsOfExperience = 5,
            Biography = "Koruyucu hekimlik, aşı programları ve genel hasta takibi konusunda deneyimli klinik hekimi."
        };

        db.Veterinarians.AddRange(vet1, vet2, vet3, vet4);
        await db.SaveChangesAsync();

        // Hekim Uzmanlık Eşleşmeleri
        db.VeterinarianSpecialties.AddRange(
            new VeterinarianSpecialty { VeterinarianId = vet1.Id, SpecialtyId = spSmallAnimal.Id },
            new VeterinarianSpecialty { VeterinarianId = vet1.Id, SpecialtyId = spDermatology.Id },
            new VeterinarianSpecialty { VeterinarianId = vet2.Id, SpecialtyId = spSurgery.Id },
            new VeterinarianSpecialty { VeterinarianId = vet2.Id, SpecialtyId = spDental.Id },
            new VeterinarianSpecialty { VeterinarianId = vet2.Id, SpecialtyId = spSmallAnimal.Id },
            new VeterinarianSpecialty { VeterinarianId = vet3.Id, SpecialtyId = spExotic.Id },
            new VeterinarianSpecialty { VeterinarianId = vet3.Id, SpecialtyId = spDermatology.Id },
            new VeterinarianSpecialty { VeterinarianId = vet4.Id, SpecialtyId = spSmallAnimal.Id },
            new VeterinarianSpecialty { VeterinarianId = vet4.Id, SpecialtyId = spExotic.Id });

        // Hekim Hizmet Eşleşmeleri
        foreach (var s in new[] { srvExam, srvVaccineCombo, srvVaccineRabies, srvGrooming })
            db.VeterinarianServices.Add(new VeterinarianService { VeterinarianId = vet1.Id, MedicalServiceId = s.Id });

        foreach (var s in new[] { srvExam, srvVaccineCombo, srvVaccineRabies, srvNeuter, srvDental })
            db.VeterinarianServices.Add(new VeterinarianService { VeterinarianId = vet2.Id, MedicalServiceId = s.Id });

        foreach (var s in new[] { srvExam, srvVaccineCombo, srvVaccineRabies, srvGrooming, srvExoticExam })
            db.VeterinarianServices.Add(new VeterinarianService { VeterinarianId = vet3.Id, MedicalServiceId = s.Id });

        foreach (var s in new[] { srvExam, srvVaccineCombo, srvVaccineRabies, srvGrooming, srvExoticExam })
            db.VeterinarianServices.Add(new VeterinarianService { VeterinarianId = vet4.Id, MedicalServiceId = s.Id });

        // Hekim Haftalık Çalışma Saatleri
        foreach (var vet in new[] { vet1, vet2, vet3, vet4 })
        {
            foreach (var day in new[]
                     {
                         DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
                         DayOfWeek.Thursday, DayOfWeek.Friday
                     })
            {
                db.VeterinarianSchedules.Add(new VeterinarianSchedule
                {
                    VeterinarianId = vet.Id,
                    DayOfWeek = day,
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(18, 0),
                    IsWorking = true
                });
            }

            db.VeterinarianSchedules.Add(new VeterinarianSchedule
            {
                VeterinarianId = vet.Id,
                DayOfWeek = DayOfWeek.Saturday,
                StartTime = new TimeOnly(9, 30),
                EndTime = new TimeOnly(14, 30),
                IsWorking = true
            });
        }

        // 7. Aşı Kataloğu
        var vacCatCombo = new VaccineCatalogItem { Name = "Kedi Karma Aşısı (FVRCP)", TargetSpecies = "Kedi", DefaultIntervalDays = 365, Description = "Feline Panleukopenia, Herpesvirus ve Calicivirus koruması." };
        var vacDogCombo = new VaccineCatalogItem { Name = "Köpek Karma Aşısı (DHPPi-L)", TargetSpecies = "Köpek", DefaultIntervalDays = 365, Description = "Distemper, Adenovirus, Parvovirus, Parainfluenza ve Leptospira koruması." };
        var vacRabies = new VaccineCatalogItem { Name = "Kuduz Aşısı", TargetSpecies = "Tümü", DefaultIntervalDays = 365, Description = "Yıllık yasal zorunlu kuduz bağışıklama aşısı." };
        var vacLeukemia = new VaccineCatalogItem { Name = "Kedi Lösemi Aşısı (FeLV)", TargetSpecies = "Kedi", DefaultIntervalDays = 365, Description = "Feline Leukemia Virus koruyucu aşısı." };
        var vacBronch = new VaccineCatalogItem { Name = "Bronşin Aşısı (Kennel Cough)", TargetSpecies = "Köpek", DefaultIntervalDays = 180, Description = "Bordetella bronchiseptica solunum yolu koruması." };
        var vacParasite = new VaccineCatalogItem { Name = "İç ve Dış Parazit Uygulaması", TargetSpecies = "Tümü", DefaultIntervalDays = 90, Description = "3 aylık periyodik paraziter koruma uygulaması." };

        db.VaccineCatalogItems.AddRange(vacCatCombo, vacDogCombo, vacRabies, vacLeukemia, vacBronch, vacParasite);
        await db.SaveChangesAsync();

        // 8. Üyeler (Hayvan Sahipleri) ve Evcil Hayvanlar ("Pamuk" dahil!)
        var owner1 = await EnsureUserAsync(userManager, "ahmet.yilmaz@ornek.com", "Uye12345!", "Ahmet Yılmaz", "0542 100 20 30", RoleNames.Member);
        var owner2 = await EnsureUserAsync(userManager, "selin.ozturk@ornek.com", "Uye12345!", "Selin Öztürk", "0543 200 30 40", RoleNames.Member);

        var petPamuk = new Pet
        {
            OwnerUserId = owner1.Id,
            Name = "Pamuk",
            Species = "Kedi",
            Breed = "Van Kedisi",
            Gender = "Dişi",
            BirthDate = new DateOnly(2023, 5, 14),
            CurrentWeightKg = 4.20m,
            MicrochipNumber = "TR-900054001234561",
            IsNeutered = true,
            Notes = "Klinik ortamında sakin, tavuklu ödül mamasını seviyor."
        };

        var petKarabas = new Pet
        {
            OwnerUserId = owner1.Id,
            Name = "Karabaş",
            Species = "Köpek",
            Breed = "Golden Retriever",
            Gender = "Erkek",
            BirthDate = new DateOnly(2021, 9, 3),
            CurrentWeightKg = 29.80m,
            MicrochipNumber = "TR-900054009876542",
            IsNeutered = false,
            Notes = "Mevsimsel polen hassasiyeti var."
        };

        var petMavis = new Pet
        {
            OwnerUserId = owner2.Id,
            Name = "Maviş",
            Species = "Kuş",
            Breed = "Muhabbet Kuşu",
            Gender = "Erkek",
            BirthDate = new DateOnly(2024, 2, 10),
            CurrentWeightKg = 0.04m,
            IsNeutered = false,
            Notes = "Gaga ve tüy kontrolü düzenli yapılıyor."
        };

        var petTarcin = new Pet
        {
            OwnerUserId = owner2.Id,
            Name = "Tarçın",
            Species = "Kedi",
            Breed = "British Shorthair",
            Gender = "Erkek",
            BirthDate = new DateOnly(2022, 11, 20),
            CurrentWeightKg = 5.40m,
            MicrochipNumber = "TR-900054004567893",
            IsNeutered = true
        };

        db.Pets.AddRange(petPamuk, petKarabas, petMavis, petTarcin);
        await db.SaveChangesAsync();

        // Kilo Geçmişi
        var today = DateOnly.FromDateTime(DateTime.Today);
        db.PetWeightLogs.AddRange(
            new PetWeightLog { PetId = petPamuk.Id, WeightKg = 3.85m, MeasuredAt = DateTime.UtcNow.AddMonths(-4), Note = "Yaz kontrolü", RecordedByUserId = vetUser1.Id },
            new PetWeightLog { PetId = petPamuk.Id, WeightKg = 4.05m, MeasuredAt = DateTime.UtcNow.AddMonths(-2), Note = "Aşı öncesi tartım", RecordedByUserId = vetUser1.Id },
            new PetWeightLog { PetId = petPamuk.Id, WeightKg = 4.20m, MeasuredAt = DateTime.UtcNow.AddDays(-10), Note = "Rutin muayene tartımı", RecordedByUserId = vetUser1.Id },
            new PetWeightLog { PetId = petKarabas.Id, WeightKg = 28.90m, MeasuredAt = DateTime.UtcNow.AddMonths(-3), Note = "Rutin tartım", RecordedByUserId = vetUser2.Id },
            new PetWeightLog { PetId = petKarabas.Id, WeightKg = 29.80m, MeasuredAt = DateTime.UtcNow.AddDays(-7), Note = "Güncel ağırlık", RecordedByUserId = owner1.Id },
            new PetWeightLog { PetId = petTarcin.Id, WeightKg = 5.40m, MeasuredAt = DateTime.UtcNow.AddDays(-14), Note = "Klinik kontrolü", RecordedByUserId = vetUser3.Id });

        // 9. Örnek Randevular + Yapılandırılmış Muayene Notu + Aşı Kayıtları
        var completedStart = DateTime.Today.AddDays(-10).AddHours(10);
        var apptCompleted1 = new Appointment
        {
            ClinicId = serdivanClinic.Id,
            PetId = petPamuk.Id,
            OwnerUserId = owner1.Id,
            VeterinarianId = vet1.Id,
            MedicalServiceId = srvExam.Id,
            StartTime = completedStart,
            EndTime = completedStart.AddMinutes(srvExam.DurationMinutes),
            DurationMinutes = srvExam.DurationMinutes,
            SnapshotPrice = srvExam.BasePrice,
            Status = AppointmentStatus.Completed,
            Channel = BookingChannel.Web,
            OwnerNotes = "Son birkaç gündür tüy dökülmesi arttı, genel kontrol rica ediyoruz.",
            ApprovedAt = completedStart.AddDays(-2),
            ApprovedByUserId = vetUser1.Id,
            CompletedAt = completedStart.AddMinutes(30)
        };

        var completedStart2 = DateTime.Today.AddDays(-5).AddHours(14);
        var apptCompleted2 = new Appointment
        {
            ClinicId = serdivanClinic.Id,
            PetId = petKarabas.Id,
            OwnerUserId = owner1.Id,
            VeterinarianId = vet2.Id,
            MedicalServiceId = srvDental.Id,
            StartTime = completedStart2,
            EndTime = completedStart2.AddMinutes(srvDental.DurationMinutes),
            DurationMinutes = srvDental.DurationMinutes,
            SnapshotPrice = srvDental.BasePrice,
            Status = AppointmentStatus.Completed,
            Channel = BookingChannel.Web,
            OwnerNotes = "Ağız kokusu ve arka dişlerde tartar mevcut.",
            ApprovedAt = completedStart2.AddDays(-1),
            ApprovedByUserId = vetUser2.Id,
            CompletedAt = completedStart2.AddMinutes(45)
        };

        var nextBusinessDay = GetNextWeekday(DateTime.Today.AddDays(2));
        var apptApproved = new Appointment
        {
            ClinicId = serdivanClinic.Id,
            PetId = petPamuk.Id,
            OwnerUserId = owner1.Id,
            VeterinarianId = vet1.Id,
            MedicalServiceId = srvVaccineRabies.Id,
            StartTime = nextBusinessDay.AddHours(11),
            EndTime = nextBusinessDay.AddHours(11).AddMinutes(srvVaccineRabies.DurationMinutes),
            DurationMinutes = srvVaccineRabies.DurationMinutes,
            SnapshotPrice = srvVaccineRabies.BasePrice,
            Status = AppointmentStatus.Approved,
            Channel = BookingChannel.Web,
            OwnerNotes = "Yaklaşan yıllık kuduz aşısı randevusu.",
            ApprovedAt = DateTime.UtcNow,
            ApprovedByUserId = vetUser1.Id
        };

        var apptPending = new Appointment
        {
            ClinicId = serdivanClinic.Id,
            PetId = petKarabas.Id,
            OwnerUserId = owner1.Id,
            VeterinarianId = vet1.Id,
            MedicalServiceId = srvGrooming.Id,
            StartTime = nextBusinessDay.AddDays(1).AddHours(15),
            EndTime = nextBusinessDay.AddDays(1).AddHours(15).AddMinutes(srvGrooming.DurationMinutes),
            DurationMinutes = srvGrooming.DurationMinutes,
            SnapshotPrice = srvGrooming.BasePrice,
            Status = AppointmentStatus.Pending,
            Channel = BookingChannel.Mcp,
            OwnerNotes = "Kış bakımı ve tırnak kesimi."
        };

        var apptOtherOwner = new Appointment
        {
            ClinicId = adapazariClinic.Id,
            PetId = petMavis.Id,
            OwnerUserId = owner2.Id,
            VeterinarianId = vet3.Id,
            MedicalServiceId = srvExoticExam.Id,
            StartTime = nextBusinessDay.AddHours(14),
            EndTime = nextBusinessDay.AddHours(14).AddMinutes(srvExoticExam.DurationMinutes),
            DurationMinutes = srvExoticExam.DurationMinutes,
            SnapshotPrice = srvExoticExam.BasePrice,
            Status = AppointmentStatus.Approved,
            Channel = BookingChannel.Web,
            OwnerNotes = "Kanat tüylerinde mevsimsel değişim kontrolü.",
            ApprovedAt = DateTime.UtcNow,
            ApprovedByUserId = vetUser3.Id
        };

        db.Appointments.AddRange(apptCompleted1, apptCompleted2, apptApproved, apptPending, apptOtherOwner);
        await db.SaveChangesAsync();

        // Muayene Notu (Gizli İç Not dahil!)
        db.ConsultationNotes.AddRange(
            new ConsultationNote
            {
                AppointmentId = apptCompleted1.Id,
                VeterinarianId = vet1.Id,
                ChiefComplaint = "Mevsim geçişine bağlı artan tüy dökülmesi ve rutin sağlık kontrolü.",
                PhysicalExamFindings = "Vücut ısısı 38.4 °C, mukozalar pembe, lenf yumruları normal, deri bütünlüğü korunmuş.",
                Diagnosis = "Mevsimsel fizyolojik tüy dökümü; patolojik dermatit bulgusuna rastlanmadı.",
                TreatmentApplied = "Deri ve tüy sağlığı için Omega-3/Omega-6 destekleyici kür planlandı.",
                Prescription = "VetoSkin Kapsül (Günde 1 adet, 30 gün süreyle mamaya karıştırılarak)",
                OwnerRecommendations = "Günlük tarama sıklığını artırınız ve taze su tüketimini takip ediniz.",
                InternalNotes = "Klinik içi not: Bir sonraki ziyarette böbrek biyokimya paneli kontrolü önerilebilir.",
                RecordedWeightKg = 4.20m
            },
            new ConsultationNote
            {
                AppointmentId = apptCompleted2.Id,
                VeterinarianId = vet2.Id,
                ChiefComplaint = "Premolar ve molar dişlerde yoğun diş taşı birikimi.",
                PhysicalExamFindings = "Evre 2 periodontal plak tespit edildi, diş eti çekilmesi minimal düzeyde.",
                Diagnosis = "Supragingival diş taşı ve hafif gingivitis.",
                TreatmentApplied = "Sedasyon altında ultrasonik detartraj ve florürlü polisaj uygulandı.",
                Prescription = "Klorheksidin oral antiseptik sprey (Günde 2 kez, 7 gün)",
                OwnerRecommendations = "İşlem sonrası ilk 24 saat yumuşak mama veriniz.",
                InternalNotes = "Klinik içi not: Sedasyon uyanışı çok rahat geçti, anestezik komplikasyon gözlenmedi.",
                RecordedWeightKg = 29.80m
            });

        // Aşı Kayıtları (Pamuk için hem geçmiş hem yaklaşan aşı kaydı — PDF MCP örneğiyle tam uyumlu!)
        db.PetVaccinations.AddRange(
            new PetVaccination
            {
                PetId = petPamuk.Id,
                VaccineCatalogItemId = vacCatCombo.Id,
                VaccineName = vacCatCombo.Name,
                AdministeredDate = today.AddMonths(-8),
                NextDoseDate = today.AddMonths(4),
                BatchNumber = "FVR-2026-441",
                Notes = "Sağ arka bacak deri altı uygulandı, reaksiyon gözlenmedi.",
                AdministeredByUserId = vetUser1.Id
            },
            new PetVaccination
            {
                PetId = petPamuk.Id,
                VaccineCatalogItemId = vacRabies.Id,
                VaccineName = vacRabies.Name,
                AdministeredDate = today.AddDays(-350),
                NextDoseDate = today.AddDays(15),
                BatchNumber = "RAB-2026-109",
                Notes = "Yıllık kuduz hatırlatma dozu yaklaşıyor.",
                AppointmentId = apptCompleted1.Id,
                AdministeredByUserId = vetUser1.Id
            },
            new PetVaccination
            {
                PetId = petPamuk.Id,
                VaccineCatalogItemId = vacParasite.Id,
                VaccineName = vacParasite.Name,
                AdministeredDate = today.AddDays(-75),
                NextDoseDate = today.AddDays(15),
                BatchNumber = "PAR-2026-882",
                Notes = "Ense damlası ve tablet uygulaması yapıldı.",
                AdministeredByUserId = vetUser1.Id
            },
            new PetVaccination
            {
                PetId = petKarabas.Id,
                VaccineCatalogItemId = vacDogCombo.Id,
                VaccineName = vacDogCombo.Name,
                AdministeredDate = today.AddMonths(-6),
                NextDoseDate = today.AddMonths(6),
                BatchNumber = "DHP-2026-310",
                Notes = "Yıllık karma aşı rapeli tamamlandı.",
                AdministeredByUserId = vetUser2.Id
            },
            new PetVaccination
            {
                PetId = petTarcin.Id,
                VaccineCatalogItemId = vacCatCombo.Id,
                VaccineName = vacCatCombo.Name,
                AdministeredDate = today.AddMonths(-11),
                NextDoseDate = today.AddDays(25),
                BatchNumber = "FVR-2026-115",
                AdministeredByUserId = vetUser3.Id
            });

        await db.SaveChangesAsync();
        logger.LogInformation("Demo verileri başarıyla yüklendi.");
    }

    private static async Task<AppUser> EnsureUserAsync(
        UserManager<AppUser> userManager,
        string email,
        string password,
        string fullName,
        string phone,
        string role,
        int? managedClinicId = null)
    {
        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null)
            return existing;

        var user = new AppUser
        {
            UserName = email,
            Email = email,
            FullName = fullName,
            PhoneNumber = phone,
            EmailConfirmed = true,
            TwoFactorEnabled = false,
            ManagedClinicId = managedClinicId,
            IsActive = true
        };

        var result = await userManager.CreateAsync(user, password);
        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(user, role);
        }

        return user;
    }

    private static DateTime GetNextWeekday(DateTime start)
    {
        var d = start.Date;
        while (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            d = d.AddDays(1);
        return d;
    }
}
