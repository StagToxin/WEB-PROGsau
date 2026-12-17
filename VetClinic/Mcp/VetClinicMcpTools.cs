using System.ComponentModel;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Server;
using VetClinic.DTOs;
using VetClinic.Services;
using VetClinic.Models;
using VetClinic.Security;

namespace VetClinic.Mcp;

[McpServerToolType]
[Authorize(AuthenticationSchemes = AuthSchemes.McpPat)]
public class VetClinicMcpTools
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly IClinicService _clinicService;
    private readonly IPetService _petService;
    private readonly IVaccinationService _vaccinationService;
    private readonly IAppointmentService _appointmentService;

    public VetClinicMcpTools(
        IClinicService clinicService,
        IPetService petService,
        IVaccinationService vaccinationService,
        IAppointmentService appointmentService)
    {
        _clinicService = clinicService;
        _petService = petService;
        _vaccinationService = vaccinationService;
        _appointmentService = appointmentService;
    }

    [McpServerTool(Name = "hizmetler")]
    [Description("Veteriner kliniklerinde sunulan aktif hizmetleri, sürelerini (dakika) ve ücretlerini (TL) JSON olarak listeler.")]
    public async Task<string> HizmetlerAsync(
        [Description("Opsiyonel klinik kimlik numarası (belirtilmezse tüm hizmetler listelenir).")] int? klinikId = null,
        CancellationToken ct = default)
    {
        var clinics = await _clinicService.GetClinicsAsync(activeOnly: true, ct);
        var services = await _clinicService.GetMedicalServicesAsync(activeOnly: true, clinicId: klinikId, ct: ct);

        return ToJson(new
        {
            basarili = true,
            klinikler = clinics.Select(c => new { c.Id, c.Name, c.District, c.City, c.Phone }),
            hizmetler = services.Select(s => new
            {
                hizmetId = s.Id,
                ad = s.Name,
                kategori = s.Category,
                sureDakika = s.DurationMinutes,
                ucretTl = s.BasePrice,
                aciklama = s.Description
            })
        });
    }

    [McpServerTool(Name = "evcil_hayvanlarim")]
    [Description("Erişim anahtarı (token) sahibi kullanıcıya ait kayıtlı evcil hayvanları, tür, ırk, doğum tarihi ve güncel kilolarıyla listeler.")]
    public async Task<string> EvcilHayvanlarimAsync(CancellationToken ct = default)
    {
        var pets = await _petService.GetMyPetsAsync(ct);
        return ToJson(new
        {
            basarili = true,
            toplam = pets.Count,
            evcilHayvanlar = pets.Select(p => new
            {
                hayvanId = p.Id,
                ad = p.Name,
                tur = p.Species,
                irk = p.Breed,
                cinsiyet = p.Gender,
                dogumTarihi = p.BirthDate.ToString("yyyy-MM-dd"),
                yas = p.AgeDisplay,
                guncelKiloKg = p.CurrentWeightKg,
                asiKayitSayisi = p.VaccinationCount
            })
        });
    }

    [McpServerTool(Name = "asi_takvimi")]
    [Description("Belirtilen evcil hayvanın geçmiş aşı kayıtlarını ve yaklaşan bir sonraki aşı doz tarihlerini döner. Aynı isimde birden fazla hayvan varsa ırk ve doğum tarihiyle hepsini listeler.")]
    public async Task<string> AsiTakvimiAsync(
        [Description("Evcil hayvanın adı (ör. Pamuk).")] string hayvanAdi,
        CancellationToken ct = default)
    {
        var res = await _vaccinationService.GetScheduleByPetNameForCurrentUserAsync(hayvanAdi, ct);
        if (!res.Succeeded || res.Data is null)
        {
            return ToJson(new
            {
                basarili = false,
                mesaj = res.Message
            });
        }

        return ToJson(new
        {
            basarili = true,
            eslesenHayvanSayisi = res.Data.Count,
            hayvanlar = res.Data.Select(p => new
            {
                hayvanId = p.PetId,
                hayvanAdi = p.PetName,
                tur = p.Species,
                irk = p.Breed,
                dogumTarihi = p.BirthDate.ToString("yyyy-MM-dd"),
                yaklasanAsilar = p.UpcomingVaccinations.Select(v => new
                {
                    asiAdi = v.VaccineName,
                    sonYapildigiTarih = v.AdministeredDate.ToString("yyyy-MM-dd"),
                    sonrakiDozTarihi = v.NextDoseDate?.ToString("yyyy-MM-dd"),
                    kalanGun = v.DaysUntilNextDose,
                    gecikmisMi = v.IsOverdue
                }),
                gecmisAsilar = p.PastVaccinations.Select(v => new
                {
                    asiAdi = v.VaccineName,
                    yapildigiTarih = v.AdministeredDate.ToString("yyyy-MM-dd"),
                    sonrakiDozTarihi = v.NextDoseDate?.ToString("yyyy-MM-dd"),
                    seriNo = v.BatchNumber,
                    not = v.Notes
                })
            })
        });
    }

    [McpServerTool(Name = "uygun_saatler")]
    [Description("Seçilen hizmet ve tarih (YYYY-MM-DD) için müsait olan veteriner hekimleri ve 15 dakikalık adımlarla boş randevu saatlerini listeler.")]
    public async Task<string> UygunSaatlerAsync(
        [Description("Alınacak hizmetin kimlik numarası (hizmetler aracından öğrenilebilir).")] int hizmetId,
        [Description("Sorgulanacak tarih (YYYY-MM-DD formatında, ör. 2026-12-10).")] string tarih,
        [Description("Opsiyonel klinik kimlik numarası.")] int? klinikId = null,
        [Description("Opsiyonel evcil hayvan kimlik numarası (türe uygun uzman hekimleri üstte sıralamak için).")] int? hayvanId = null,
        CancellationToken ct = default)
    {
        if (!DateOnly.TryParseExact(tarih.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate)
            && !DateOnly.TryParse(tarih.Trim(), out parsedDate))
        {
            return ToJson(new
            {
                basarili = false,
                mesaj = "Geçersiz tarih formatı. Lütfen YYYY-MM-DD formatında giriniz (ör. 2026-12-10)."
            });
        }

        var res = await _appointmentService.GetAvailableSlotsAsync(hizmetId, parsedDate, klinikId, hayvanId, ct);
        if (!res.Succeeded || res.Data is null)
        {
            return ToJson(new
            {
                basarili = false,
                mesaj = res.Message
            });
        }

        return ToJson(new
        {
            basarili = true,
            tarih = parsedDate.ToString("yyyy-MM-dd"),
            hizmetId,
            musaitHekimSayisi = res.Data.Count,
            hekimler = res.Data.Select(v => new
            {
                hekimId = v.VeterinarianId,
                hekimAdi = $"{v.Title} {v.VeterinarianName}",
                klinikId = v.ClinicId,
                klinikAdi = v.ClinicName,
                turUzmanligiEslesiyor = v.MatchesPetSpeciesSpecialty,
                uzmanliklar = v.Specialties,
                uygunSaatler = v.AvailableTimes
            })
        });
    }

    [McpServerTool(Name = "randevularim")]
    [Description("Kullanıcının geçmiş ve aktif randevularını durum, hekim, hizmet ve ücret bilgileriyle listeler.")]
    public async Task<string> RandevularimAsync(
        [Description("Opsiyonel durum filtresi: Bekliyor, Onaylandi, Reddedildi, Tamamlandi, Iptal.")] string? durum = null,
        CancellationToken ct = default)
    {
        AppointmentStatus? parsedStatus = durum?.Trim().ToLowerInvariant() switch
        {
            "bekliyor" or "pending" => AppointmentStatus.Pending,
            "onaylandi" or "onaylandı" or "approved" => AppointmentStatus.Approved,
            "reddedildi" or "rejected" => AppointmentStatus.Rejected,
            "tamamlandi" or "tamamlandı" or "completed" => AppointmentStatus.Completed,
            "iptal" or "cancelled" => AppointmentStatus.Cancelled,
            _ => null
        };

        var list = await _appointmentService.GetAppointmentsForCurrentUserAsync(parsedStatus, ct: ct);
        return ToJson(new
        {
            basarili = true,
            toplam = list.Count,
            randevular = list.Select(a => new
            {
                randevuId = a.Id,
                hayvanAdi = a.PetName,
                klinik = a.ClinicName,
                hekim = $"{a.VeterinarianTitle} {a.VeterinarianName}",
                hizmet = a.ServiceName,
                baslangic = a.StartTime.ToString("yyyy-MM-dd HH:mm"),
                bitis = a.EndTime.ToString("yyyy-MM-dd HH:mm"),
                sureDakika = a.DurationMinutes,
                ucretTl = a.SnapshotPrice,
                durum = a.StatusDisplay,
                kanal = a.ChannelDisplay,
                redGerekcesi = a.RejectionReason
            })
        });
    }

    [McpServerTool(Name = "randevu_olustur")]
    [Description("Kullanıcının evcil hayvanı için 'Bekliyor' durumunda yeni randevu oluşturur. Çakışma veya çalışma saati uyumsuzluğu varsa nedenini açıkça döner.")]
    public async Task<string> RandevuOlusturAsync(
        [Description("Evcil hayvan kimlik numarası (evcil_hayvanlarim aracından alınır).")] int hayvanId,
        [Description("Hizmet kimlik numarası (hizmetler aracından alınır).")] int hizmetId,
        [Description("Randevu başlangıç tarih ve saati (YYYY-MM-DD HH:mm veya ISO formatı, ör. 2026-12-10 10:30).")] string tarihSaat,
        [Description("Opsiyonel veteriner hekim kimlik numarası (belirtilmezse veya 0 verilirse uygun uzman hekim otomatik atanır).")] int? hekimId = null,
        [Description("Opsiyonel sahip notu veya şikayet açıklaması.")] string? not = null,
        CancellationToken ct = default)
    {
        string[] formats = ["yyyy-MM-dd HH:mm", "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss", "dd.MM.yyyy HH:mm"];
        if (!DateTime.TryParseExact(tarihSaat.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedStart)
            && !DateTime.TryParse(tarihSaat.Trim(), out parsedStart))
        {
            return ToJson(new
            {
                basarili = false,
                mesaj = "Geçersiz tarih/saat formatı. Lütfen 'YYYY-MM-DD HH:mm' (ör. 2026-12-10 10:30) formatında gönderiniz."
            });
        }

        var res = await _appointmentService.CreateAppointmentAsync(new CreateAppointmentInput
        {
            PetId = hayvanId,
            MedicalServiceId = hizmetId,
            VeterinarianId = hekimId is > 0 ? hekimId : null,
            StartTime = parsedStart,
            OwnerNotes = not,
            Channel = BookingChannel.Mcp
        }, ct);

        if (!res.Succeeded || res.Data is null)
        {
            return ToJson(new
            {
                basarili = false,
                mesaj = res.Message
            });
        }

        var a = res.Data;
        return ToJson(new
        {
            basarili = true,
            mesaj = res.Message,
            randevu = new
            {
                randevuId = a.Id,
                hayvan = a.PetName,
                klinik = a.ClinicName,
                hekim = $"{a.VeterinarianTitle} {a.VeterinarianName}",
                hizmet = a.ServiceName,
                baslangic = a.StartTime.ToString("yyyy-MM-dd HH:mm"),
                bitis = a.EndTime.ToString("yyyy-MM-dd HH:mm"),
                sureDakika = a.DurationMinutes,
                ucretTl = a.SnapshotPrice,
                durum = a.StatusDisplay,
                kanal = a.ChannelDisplay
            }
        });
    }

    [McpServerTool(Name = "randevu_iptal")]
    [Description("Kullanıcının kendisine ait bekleyen veya onaylanmış bir randevusunu iptal eder.")]
    public async Task<string> RandevuIptalAsync(
        [Description("İptal edilecek randevunun kimlik numarası.")] int randevuId,
        CancellationToken ct = default)
    {
        var res = await _appointmentService.CancelAsync(randevuId, ct);
        return ToJson(new
        {
            basarili = res.Succeeded,
            mesaj = res.Message
        });
    }

    private static string ToJson(object payload) => JsonSerializer.Serialize(payload, JsonOpts);
}
