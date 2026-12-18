# PatiKlinik — Veteriner Kliniği Randevu ve Hasta Takip Sistemi

- **Proje Başlığı:** PatiKlinik — Veteriner Kliniği Randevu ve Hasta Takip Sistemi
- **Öğrenciler:**
  - `B241200013` — **Necati Uğur Şirin**
  - `B241200052` — **Yusuf Serdar Çetin**
- **Ders Grubu:** A Grubu
- **GitHub Bağlantısı:** https://github.com/StagToxin/WEB-PROGsau

---

## 1. Projenin Tanıtımı ve Amacı

**PatiKlinik**, veteriner kliniklerinin sunduğu tıbbi ve bakım hizmetlerini, veteriner hekimlerin uzmanlık alanları ile çalışma/izin takvimlerini, hayvan sahiplerinin evcil hayvan profillerini, kilo ve aşı geçmişlerini ve çakışma kontrollü randevu süreçlerini dijital ortamda yöneten katmanlı bir **ASP.NET Core MVC (.NET 10 LTS)** web uygulamasıdır.

Uygulama, klasik web arayüzünün yanı sıra aynı iş kurallarını ve servis katmanını paylaşan **DTO tabanlı bir REST API (`api/v1`)** ve yapay zekâ asistanlarının (VS Code Copilot, Claude Desktop, MCP Inspector vb.) doğrudan güvenli sorgulama ve randevu işlemi yapabilmesini sağlayan **yetkilendirmeli bir MCP (`ModelContextProtocol.AspNetCore`) sunucusu** barındırır. Böylece bir hayvan sahibi yapay zekâ asistanına *"Pamuk'un bir sonraki aşısı ne zaman?"* diye sorduğunda asistan doğrudan uygulamanın MCP araçlarını çağırarak gerçek veritabanı kaydından yanıt üretir.

### Temel Özellikler
- **Çoklu Klinik, Hizmet ve Çalışma Saati Yönetimi:** Her klinik için günde birden fazla çalışma aralığı (ör. `09:00–12:30` ve `13:30–18:30`), hafta sonu mesaisi, resmi tatil/kapalı gün tanımları ve süre/ücret detaylı hizmet CRUD işlemleri.
- **Veteriner Hekim ve Müsaitlik Yönetimi:** Hekimlerin uzmanlık alanları ve verebildiği hizmetler çoka-çok (`M2M`) yapıda tanımlanır; haftalık çalışma programı ve tarih/saat bazlı izin kayıtları randevu motoruna doğrudan etki eder.
- **Evcil Hayvan, Kilo Geçmişi ve Aşı Karnesi:** Üyeler birden fazla evcil hayvan (fotoğraf, mikroçip, tür/ırk) kaydedebilir, kilo değişim geçmişini izleyebilir ve katalogdan otomatik sonraki doz önerili aşı kaydı tutabilir. Veteriner hekimler katalog dışı özel aşı adı girebilir ve aşıyı randevuya bağlayabilir.
- **15 Dakika Adımlı Randevu ve Süre Dahil Çakışma Motoru:** Randevular 2 saat – 60 gün penceresinde, 15 dakikalık sabit adımlarla oluşturulur. Hizmet süresi (`DurationMinutes`) çakışma hesabına dahildir; `Bekliyor` ve `Onaylandı` durumları saati meşgul sayar. *"Hekim Fark Etmez"* seçeneği ve hayvanın türüne uygun uzmanlığı bulunan hekimlerin üstte sıralanması desteklenir.
- **Onay Mekanizması ve Yapılandırılmış Muayene Notu:** Randevular `Bekliyor` durumunda açılır; ilgili hekim, klinik yöneticisi veya Admin onaylar ya da zorunlu gerekçe girerek reddeder. Tamamlanan randevularda şikayet, fiziksel bulgu, teşhis, tedavi, reçete, sahip önerisi ve **hayvan sahibinden gizlenen klinik içi gizli not (`InternalNotes`)** kaydedilir; düzenlemelerde önceki sürümler arşivlenir.
- **Rol Bazlı ve Kaynak Bazlı Yetkilendirme (IDOR Koruması):** `Admin`, `KlinikYoneticisi`, `Veteriner` ve `Uye` olmak üzere 4 rol bulunur. Merkezi `IResourceAuthorizationService` sayesinde URL'de `id` değiştirerek başka bir üyenin hayvanına, aşısına veya randevusuna erişim `403 Forbidden` ile engellenir.

---

## 2. Mimari Yapı ve Kullanılan Teknolojiler

İş kurallarının tek bir merkezde toplanması ilkesi doğrultusunda proje, Visual Studio **ASP.NET Core Web App (Model-View-Controller)** klasör yapısında tasarlanmış olup MVC Controller'ları, REST API Controller'ları ve MCP araçlarının tamamı `Services/` klasöründeki ortak servis katmanını çağırır:

```mermaid
flowchart LR
    MVC["MVC Arayüzü (Controllers & Areas)"] --> SRV["Ortak Servis Katmanı (Services & DTOs)"]
    API["REST API (Controllers/Api + JWT / Cookie)"] --> SRV
    MCP["MCP Sunucusu (Mcp + PAT Bearer)"] --> SRV
    SRV --> DATA["EF Core AppDbContext & Identity (Data / Migrations)"]
    DATA --> MODELS["Veritabanı Varlıkları (Models)"]
```

### Klasör Yapısı (`VetClinic`)
- `Areas/` — Rol bazlı paneller (`Admin`, `Vet`, `Member`)
- `Controllers/` — Genel MVC Controller'ları (`HomeController`, `AccountController`) ve `Api/` altında REST API `v1` Controller'ları
- `Data/` — `AppDbContext`, `AppUser` / `AppRole`, `DbSeeder` ve `Migrations/`
- `DTOs/` — Servis katmanı ve REST API veri transfer modelleri
- `Mcp/` — `ModelContextProtocol.AspNetCore` Türkçe MCP araçları (`VetClinicMcpTools`)
- `Models/` — Veritabanı varlık sınıfları, enumlar ve randevu durum geçiş kuralları
- `Services/` — MVC, REST API ve MCP'nin ortak kullandığı iş kuralları ve kaynak bazlı yetkilendirme servisleri
- `ViewModels/` — Giriş, kayıt ve profil ekran modelleri
- `Views/` — Tabler (Bootstrap 5) Razor görünümleri ve ortak `_Layout` / `_PanelLayout` şablonları

| Katman / Teknoloji | Açıklama |
| :--- | :--- |
| **Çatı & Dil** | ASP.NET Core MVC (`.NET 10.0 LTS`), C# |
| **Veritabanı & ORM** | SQL Server LocalDB (Windows Authentication — parolasız bağlantı), EF Core `10.0.15` Code First & Migrations, LINQ |
| **Kimlik & Güvenlik** | ASP.NET Core Identity (4 Rol, 5 hatalı girişte 10 dk kilit), JWT Bearer (`api/v1`), SHA-256 Hash'li Kişisel Erişim Token'ı (`/mcp`), Rate Limiting, CSP / X-Frame-Options / HSTS, Soft Delete & Audit Log |
| **Yapay Zekâ (MCP)** | `ModelContextProtocol.AspNetCore` (`2.4.1`) — Streamable HTTP üzerinden 7 Türkçe araç |
| **Ön Yüz (Front-End)** | Tabler (Bootstrap 5), Turkuaz & Fildişi tema + Karanlık Mod, jQuery & Unobtrusive Validation (`tr-TR` ondalık virgül uyumlu), `Chart.js`, `FullCalendar`, `Scalar.AspNetCore` |
| **API & Test Araçları** | OpenAPI `v1` + `Scalar.AspNetCore` (`/scalar/v1`), VS Code MCP İstemcisi / MCP Inspector |

---

## 3. Veritabanı Modeli (ER Diyagramı)

Sistemde tüm temel varlıklar `AuditableEntity` üzerinden oluşturma/güncelleme izlerini ve `DeletedAt` (Soft Delete global filtre) alanını taşır:

```mermaid
erDiagram
    Clinics ||--o{ ClinicWorkingHours : "calisma_saatleri"
    Clinics ||--o{ ClinicClosedDays : "kapali_gunler"
    Clinics ||--o{ ClinicServices : "sunulan_hizmetler"
    MedicalServices ||--o{ ClinicServices : "klinik_eslesmesi"
    Clinics ||--o{ Veterinarians : "gorevli_hekimler"
    Veterinarians ||--o{ VeterinarianSpecialties : "uzmanliklari"
    Specialties ||--o{ VeterinarianSpecialties : "hekim_eslesmesi"
    Veterinarians ||--o{ VeterinarianServices : "verdigi_hizmetler"
    MedicalServices ||--o{ VeterinarianServices : "hekim_hizmet"
    Veterinarians ||--o{ VeterinarianSchedules : "haftalik_mesai"
    Veterinarians ||--o{ VeterinarianLeaves : "izinler"
    AspNetUsers ||--o{ Pets : "sahibi"
    AspNetUsers ||--o{ PersonalAccessTokens : "mcp_anahtarlari"
    Pets ||--o{ PetWeightLogs : "kilo_gecmisi"
    Pets ||--o{ PetVaccinations : "asi_kayitlari"
    VaccineCatalogItems ||--o{ PetVaccinations : "katalog_referansi"
    Pets ||--o{ Appointments : "randevular"
    Veterinarians ||--o{ Appointments : "atanan_hekim"
    MedicalServices ||--o{ Appointments : "alinan_hizmet"
    Clinics ||--o{ Appointments : "klinik"
    Appointments ||--o| ConsultationNotes : "muayene_notu"
    ConsultationNotes ||--o{ ConsultationNoteRevisions : "surum_gecmisi"

    Clinics {
        int Id PK
        string Name
        string City
        string District
        string Phone
        bool IsActive
    }
    MedicalServices {
        int Id PK
        string Name
        string Category
        int DurationMinutes
        decimal BasePrice
    }
    Veterinarians {
        int Id PK
        int UserId FK
        int ClinicId FK
        string FullName
        string Title
        string LicenseNumber
    }
    Pets {
        int Id PK
        int OwnerUserId FK
        string Name
        string Species
        string Breed
        date BirthDate
        decimal CurrentWeightKg
    }
    PetVaccinations {
        int Id PK
        int PetId FK
        int VaccineCatalogItemId FK
        string VaccineName
        date AdministeredDate
        date NextDoseDate
    }
    Appointments {
        int Id PK
        int ClinicId FK
        int PetId FK
        int VeterinarianId FK
        int MedicalServiceId FK
        datetime StartTime
        datetime EndTime
        int DurationMinutes
        decimal SnapshotPrice
        int Status
        int Channel
    }
    ConsultationNotes {
        int Id PK
        int AppointmentId FK
        string ChiefComplaint
        string Diagnosis
        string TreatmentApplied
        string InternalNotes
    }
```

---

## 4. Kurulum, Çalıştırma ve Hazır Demo Hesapları

Uygulama Windows kimlik doğrulamalı **SQL Server LocalDB** kullandığından bağlantı dizesinde herhangi bir parola bulunmaz ve ilk açılışta veritabanı tablolarını (`MigrateAsync`) ve demo kayıtlarını (`DbSeeder`) otomatik oluşturur:

```powershell
git clone https://github.com/StagToxin/WEB-PROGsau.git
cd WEB-PROGsau
dotnet restore VetClinic.sln
dotnet run --project VetClinic
```

Uygulama varsayılan olarak `http://localhost:5140` adresinde açılır (`Development` modunda OpenAPI/Scalar arayüzü: `http://localhost:5140/scalar/v1`).

| Rol | E-posta | Şifre | Açıklama |
| :--- | :--- | :--- | :--- |
| **Admin** | `B241200013@sakarya.edu.tr` | `sau` | Tüm klinikler, hizmetler, hekimler, kullanıcılar ve hekim bazlı ciro raporu |
| **Admin (Ekip Üyesi)** | `B241200052@sakarya.edu.tr` | `sau` | Tüm klinikler, hizmetler, hekimler, kullanıcılar ve hekim bazlı ciro raporu |
| **Klinik Yöneticisi** | `yonetici@patiklinik.com` | `Klinik123!` | Yalnızca kendi kliniğinin (`Serdivan Merkez`) saat, hekim ve randevu yönetimi |
| **Veteriner Hekim** | `elif.kaya@patiklinik.com` | `Hekim123!` | FullCalendar takvim, kendi randevularını onay/red, muayene notu ve hasta/aşı takibi |
| **Veteriner Hekim 2** | `burak.demir@patiklinik.com` | `Hekim123!` | Cerrahi ve diş sağlığı uzmanı hekim hesabı |
| **Üye (Hayvan Sahibi)** | `ahmet.yilmaz@ornek.com` | `Uye12345!` | **Pamuk** (Van Kedisi) ve **Karabaş** (Golden Retriever) sahibi |
| **Üye 2 (IDOR Testi)** | `selin.ozturk@ornek.com` | `Uye12345!` | **Maviş** (Muhabbet Kuşu) ve **Tarçın** (British Shorthair) sahibi |

---

## 5. Uygulama Ekran Görüntüleri

### Vitrin Ana Sayfa (Turkuaz & Fildişi Tabler Teması)
![Vitrin Ana Sayfa](docs/screenshots/01-vitrin-ana-sayfa.png)

### Admin Yönetim Paneli ve Chart.js Ciro Raporları (REST API Beslemeli)
![Admin Dashboard ve Ciro Raporu](docs/screenshots/02-admin-rapor-chartjs.png)

### Veteriner Hekim Paneli (FullCalendar Takvim & Onay Kuyruğu)
![Veteriner Hekim FullCalendar](docs/screenshots/03-hekim-fullcalendar.png)

### Hayvan Sahibi Adım Adım Randevu Alma Sihirbazı (15 dk Adım & Tür Uzmanı Önceliği)
![Üye Randevu Alma Ekranı](docs/screenshots/04-uye-randevu-alma.png)

### Evcil Hayvan ("Pamuk") Dijital Aşı Karnesi, Kilo ve Muayene Geçmişi
![Pamuk Aşı ve Muayene Kartı](docs/screenshots/05-pamuk-asi-muayene-karti.png)

### Scalar REST API Dokümantasyon ve Test Arayüzü (`/scalar/v1`)
![Scalar REST API](docs/screenshots/06-scalar-rest-api.png)

---

## 6. REST API Uç Noktaları ve Örnek İstek / Cevap

Tüm REST API uç noktaları `/api/v1` altında konumlandırılmış olup entity yerine **DTO** döndürür ve uygun HTTP durum kodlarını (`200 OK`, `201 Created`, `400 Bad Request`, `401 Unauthorized`, `403 Forbidden`, `404 Not Found`) kullanır.

| Metot & Uç Nokta | Yetki | Açıklama |
| :--- | :--- | :--- |
| `POST /api/v1/auth/token` | Açık | E-posta ve şifre doğrulamasıyla JWT Bearer token üretir (`200`, `401`, `423`). |
| `GET /api/v1/veterinarians` | Açık | Klinik, uzmanlık, hizmet ve metin aramasına göre LINQ ile hekimleri filtreler (`200`). |
| `GET /api/v1/veterinarians/available` | Açık | `serviceId` ve `date` parametrelerine göre müsait hekimleri ve boş saatleri döner (`200`, `400`, `404`). |
| `GET /api/v1/pets/{petId}/vaccinations` | JWT / Cookie | Hayvanın geçmiş ve yaklaşan aşılarını döner; başkasının hayvanı için `403 Forbidden` verir. |
| `POST /api/v1/appointments` | JWT / Cookie | Çakışma kontrolü yaparak `Bekliyor` durumunda randevu oluşturur (`201 Created`, `400`, `403`). |
| `GET /api/v1/reports/services-revenue` | Admin / Yönetici | Tarih aralığına göre hizmet bazlı randevu sayısı ve ciro raporu döner (`200`, `403`). |

### Örnek İstek: Evcil Hayvanın Aşı Takvimi (`GET /api/v1/pets/1/vaccinations`)

```http
GET /api/v1/pets/1/vaccinations HTTP/1.1
Host: localhost:5140
Authorization: Bearer <JWT_TOKEN>
```

### Örnek Cevap (`200 OK`)

```json
{
  "petId": 1,
  "petName": "Pamuk",
  "species": "Kedi",
  "breed": "Van Kedisi",
  "birthDate": "2023-05-14",
  "pastVaccinations": [
    {
      "id": 3,
      "petId": 1,
      "petName": "Pamuk",
      "vaccineName": "İç ve Dış Parazit Uygulaması",
      "administeredDate": "2026-09-23",
      "nextDoseDate": "2026-12-22",
      "daysUntilNextDose": 15,
      "isUpcoming": true,
      "isOverdue": false,
      "batchNumber": "PAR-2026-882"
    },
    {
      "id": 2,
      "petId": 1,
      "petName": "Pamuk",
      "vaccineName": "Kuduz Aşısı",
      "administeredDate": "2025-12-22",
      "nextDoseDate": "2026-12-22",
      "daysUntilNextDose": 15,
      "isUpcoming": true,
      "isOverdue": false,
      "batchNumber": "RAB-2026-109"
    }
  ],
  "upcomingVaccinations": [
    {
      "id": 2,
      "vaccineName": "Kuduz Aşısı",
      "administeredDate": "2025-12-22",
      "nextDoseDate": "2026-12-22",
      "daysUntilNextDose": 15
    }
  ]
}
```

---

## 7. Yapay Zekâ Entegrasyonu — MCP (Model Context Protocol) Sunucusu

Uygulama, resmî `ModelContextProtocol.AspNetCore` (`2.4.1`) SDK'sı ile `/mcp` adresinde Streamable HTTP tabanlı bir MCP sunucusu yayınlar.

### Güvenlik ve Kişisel Erişim Anahtarı (PAT)
- Kullanıcı giriş yaptıktan sonra **Profil & MCP Anahtarları** (`/Account/Profile`) sayfasından `vtk_...` önekiyle kişisel erişim anahtarı üretir. Veritabanında yalnızca **SHA-256 hash** değeri, son geçerlilik tarihi ve iptal durumu tutulur.
- Yetkisiz `/mcp` istekleri `401 Unauthorized` ile reddedilir; geçerli Bearer token ile yapılan çağrılarda araçlar yalnızca token sahibinin verisini döndürür.

### VS Code (`.vscode/mcp.json`) Bağlantı Yapılandırması

```json
{
  "servers": {
    "patiklinik": {
      "type": "http",
      "url": "http://localhost:5140/mcp",
      "headers": {
        "Authorization": "Bearer vtk_sizin_kisisel_erisim_anahtariniz"
      }
    }
  }
}
```

### Sunulan MCP Araçları (7 Araç — 2 Veri Yazan, 5 Veri Okuyan)

| MCP Aracı | Tür | Parametreler | Açıklama |
| :--- | :--- | :--- | :--- |
| `hizmetler` | Okuma | `klinikId?` | Aktif klinikleri ve sunulan hizmetlerin süre/ücret bilgilerini döner. |
| `evcil_hayvanlarim` | Okuma | — | Token sahibine ait kayıtlı evcil hayvanları listeler. |
| `asi_takvimi` | Okuma | `hayvanAdi` | Evcil hayvanın geçmiş ve yaklaşan aşı dozlarını döner (çoklu eşleşmede ırk ve doğum tarihiyle ayırt eder). |
| `uygun_saatler` | Okuma | `hizmetId, tarih, klinikId?, hayvanId?` | Seçilen gün ve hizmet süresi için boş olan hekim ve 15 dk adımlı saatleri listeler. |
| `randevularim` | Okuma | `durum?` | Kullanıcının randevularını durum filtresiyle listeler. |
| `randevu_olustur` | **Veri Yazan** | `hayvanId, hizmetId, tarihSaat, hekimId?, not?` | `Bekliyor` durumunda (`Kanal: MCP Asistan`) randevu oluşturur; çakışma varsa nedenini açıklar. |
| `randevu_iptal` | **Veri Yazan** | `randevuId` | Kullanıcının kendi bekleyen/onaylı randevusunu iptal eder. |

### MCP İstemcisinden Çağrılma Ekran Görüntüsü
![MCP İstemci Çağrısı](docs/screenshots/07-mcp-istemci-cagrisi.png)
