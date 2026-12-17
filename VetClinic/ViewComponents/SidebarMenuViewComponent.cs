using Microsoft.AspNetCore.Mvc;
using VetClinic.Services;
using VetClinic.Models;

namespace VetClinic.ViewComponents;

public record NavMenuItem(string Title, string Url, string IconSvg, string MatchPrefix);

public class SidebarMenuViewComponent : ViewComponent
{
    private readonly ICurrentUserService _currentUser;

    public SidebarMenuViewComponent(ICurrentUserService currentUser)
    {
        _currentUser = currentUser;
    }

    public IViewComponentResult Invoke()
    {
        var items = new List<NavMenuItem>();

        if (_currentUser.IsInRole(RoleNames.Admin))
        {
            items.Add(new("Yönetim Özeti & Raporlar", "/Admin/Dashboard", "📊", "/Admin/Dashboard"));
            items.Add(new("Klinikler & Saatler", "/Admin/Clinics", "🏥", "/Admin/Clinics"));
            items.Add(new("Hizmetler & Ücretler", "/Admin/Services", "🩺", "/Admin/Services"));
            items.Add(new("Veteriner Hekimler", "/Admin/Veterinarians", "👨‍⚕️", "/Admin/Veterinarians"));
            items.Add(new("Tüm Randevular", "/Admin/Appointments", "📅", "/Admin/Appointments"));
            items.Add(new("Kullanıcı & Rol Yönetimi", "/Admin/Users", "🛡️", "/Admin/Users"));
        }
        else if (_currentUser.IsInRole(RoleNames.ClinicManager))
        {
            items.Add(new("Klinik Raporları", "/Admin/Dashboard", "📊", "/Admin/Dashboard"));
            items.Add(new("Kliniğim & Çalışma Saatleri", "/Admin/Clinics", "🏥", "/Admin/Clinics"));
            items.Add(new("Hizmet Tanımları", "/Admin/Services", "🩺", "/Admin/Services"));
            items.Add(new("Klinik Hekimleri", "/Admin/Veterinarians", "👨‍⚕️", "/Admin/Veterinarians"));
            items.Add(new("Klinik Randevuları", "/Admin/Appointments", "📅", "/Admin/Appointments"));
        }

        if (_currentUser.IsInRole(RoleNames.Veterinarian))
        {
            items.Add(new("Hekim Takvimi (FullCalendar)", "/Vet/Dashboard", "🗓️", "/Vet/Dashboard"));
            items.Add(new("Randevu & Muayene Notları", "/Vet/Appointments", "📋", "/Vet/Appointments"));
            items.Add(new("Hasta & Aşı Takibi", "/Vet/Patients", "🐾", "/Vet/Patients"));
        }

        if (_currentUser.IsInRole(RoleNames.Member))
        {
            items.Add(new("Üye Özeti", "/Member/Dashboard", "🏠", "/Member/Dashboard"));
            items.Add(new("Evcil Hayvanlarım", "/Member/Pets", "🐱", "/Member/Pets"));
            items.Add(new("Aşı Takvimim", "/Member/Vaccinations", "💉", "/Member/Vaccinations"));
            items.Add(new("Randevularım", "/Member/Appointments", "📅", "/Member/Appointments"));
            items.Add(new("Yeni Randevu Al", "/Member/Appointments/Book", "➕", "/Member/Appointments/Book"));
        }

        items.Add(new("Profil & MCP Anahtarları", "/Account/Profile", "🔑", "/Account/Profile"));

        return View(items);
    }
}
