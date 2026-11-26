# ESS Mobile — Employee Self Service (.NET MAUI)

Aplikasi Employee Self Service lintas platform (Android, iOS, Windows) berbasis **.NET 10 MAUI** dengan pola **MVVM** (CommunityToolkit.Mvvm).

## Fitur

| Modul | Fungsi |
|---|---|
| **Login** | Login NIK/email + password, token disimpan di SecureStorage, auto-login bila sesi masih berlaku |
| **Beranda** | Sapaan, status absensi hari ini, sisa cuti, pengajuan menunggu, gaji bersih terakhir, pengumuman |
| **Absensi** | Jam berjalan, clock-in/clock-out dengan GPS, deteksi terlambat, riwayat per bulan + ringkasan |
| **Cuti** | Saldo per jenis cuti, riwayat pengajuan berstatus warna, ajukan cuti (hitung hari kerja otomatis), batalkan pengajuan |
| **Slip Gaji** | Daftar slip per tahun, detail pendapatan/potongan (BPJS, PPh 21), bagikan ringkasan |
| **Klaim Reimbursement** | Plafon tahunan per jenis (progress bar), ajukan klaim dengan foto kamera/galeri atau PDF (maks. 5 MB), validasi plafon & batas 90 hari, status Menunggu → Disetujui → Dibayar bersama gaji, batalkan klaim |
| **Persetujuan Tim** *(atasan)* | Dua kategori **Cuti** dan **Klaim**. Kotak masuk pengajuan tim (Menunggu/Riwayat), setujui cepat dari daftar, detail berisi saldo pemohon & rekan tim yang cuti di tanggal sama, tolak wajib dengan alasan |
| **Notifikasi** | Push ke HP (Android FCM, iOS APNs) saat cuti/klaim diajukan atau diputuskan; ketuk notifikasi → langsung ke halaman terkait; pusat notifikasi in-app dengan lonceng & badge belum dibaca, tandai semua dibaca |
| **Profil** | Data kepegawaian, masa kerja, ubah telepon & alamat, logout |

## Menjalankan

Prasyarat: .NET 10 SDK + workload MAUI (`dotnet workload install maui`), serta Android SDK / Xcode sesuai target.

```bash
cd EssApp
dotnet build -t:Run -f net10.0-android          # Android emulator/perangkat
dotnet build -t:Run -f net10.0-ios              # iOS (di Mac)
dotnet build -t:Run -f net10.0-windows10.0.19041.0   # Windows
```

Atau buka `EssApp.csproj` di Visual Studio 2022/2026 lalu pilih target dan tekan F5.

**Akun demo** (mode mock aktif secara default, password semua `password`):

| NIK | Nama | Peran |
|---|---|---|
| `MGR001` | Siti Rahmawati | Atasan — melihat menu Persetujuan Cuti Tim |
| `EMP001` | Budi Santoso | Karyawan |
| `EMP002` | Dewi Lestari | Karyawan (cutinya bentrok dengan Budi → contoh peringatan) |
| `EMP003` | Andi Pratama | Karyawan |

Alur demo klaim: login `EMP001` → Beranda › **Klaim Biaya** → ajukan klaim + foto → login `MGR001` → Persetujuan Tim › tab **Klaim** → lihat bukti → setujui/tolak.

Alur demo cuti: login `EMP001` → ajukan cuti → logout → login `MGR001` → Beranda › **Tinjau** → setujui/tolak → login lagi sebagai `EMP001` untuk melihat statusnya.

> Jika memakai .NET 9, ganti `net10.0` menjadi `net9.0` di `EssApp.csproj` dan sesuaikan versi `Microsoft.Extensions.Logging.Debug` ke `9.0.x`.

## Struktur

```
EssApp/
├── AppSettings.cs            ← UseMockApi, ApiBaseUrl, jam masuk kerja
├── MauiProgram.cs            ← registrasi DI (services, viewmodels, pages)
├── AppShell.xaml             ← routing: login + TabBar 5 menu
├── Models/                   ← Employee, Leave*, AttendanceRecord, Payslip, Announcement
├── Services/
│   ├── IEssApiService.cs     ← kontrak API
│   ├── MockEssApiService.cs  ← data contoh multi-user di memori
│   ├── HttpEssApiService.cs  ← implementasi REST (Bearer token)
│   ├── AuthService.cs        ← login / logout / restore sesi
│   ├── SessionStore.cs       ← SecureStorage + Preferences
│   └── DialogService.cs
├── ViewModels/               ← BaseViewModel (busy + error handling terpusat) & VM tiap halaman
├── Views/                    ← halaman XAML (compiled bindings via x:DataType)
├── Converters/
├── Resources/                ← Colors, Styles, ikon tab (SVG), app icon, splash
└── Platforms/                ← Android, iOS, Windows (izin lokasi sudah dikonfigurasi)
```

## Menghubungkan ke backend sungguhan

1. Di `AppSettings.cs` ubah `UseMockApi => false` dan isi `ApiBaseUrl`.
2. Sediakan endpoint berikut (JSON camelCase, enum sebagai string, header `Authorization: Bearer <token>`):

| Method | Endpoint | Body / Query | Respons |
|---|---|---|---|
| POST | `auth/login` | `{ username, password }` | `{ token, expiresAt, employee }` |
| GET | `employees/me` | – | `Employee` |
| PUT | `employees/me` | `{ phone, address }` | `Employee` |
| GET | `leaves/balances?year=` | – | `LeaveBalance[]` |
| GET | `leaves` | – | `LeaveRequest[]` |
| POST | `leaves` | `{ type, startDate, endDate, reason }` | `LeaveRequest` |
| POST | `leaves/{id}/cancel` | – | 200/204 |
| GET | `attendance/today` | – | `AttendanceRecord` atau 204 |
| GET | `attendance?year=&month=` | – | `AttendanceRecord[]` |
| POST | `attendance/clock-in` | `{ latitude, longitude, timestamp }` | `AttendanceRecord` |
| POST | `attendance/clock-out` | `{ latitude, longitude, timestamp }` | `AttendanceRecord` |
| GET | `approvals?status=pending\|history` | – | `LeaveRequest[]` tim atasan |
| GET | `approvals/{id}` | – | `{ request, balance, teamConflicts[] }` |
| POST | `approvals/{id}/approve` | `{ note }` | `LeaveRequest` |
| POST | `approvals/{id}/reject` | `{ note }` (wajib) | `LeaveRequest` |
| GET | `claims/limits?year=` | – | `ClaimLimit[]` |
| GET | `claims` | – | `Claim[]` milik user |
| GET | `claims/{id}` | – | `Claim` (pemilik atau atasannya) |
| GET | `claims/{id}/receipt` | – | file bukti (image/* atau application/pdf) |
| POST | `claims` | **multipart/form-data**: `type`, `expenseDate`, `amount`, `description`, file `receipt` | `Claim` |
| POST | `claims/{id}/cancel` | – | 200/204 |
| GET | `approvals/claims?status=pending\|history` | – | `Claim[]` tim atasan |
| POST | `approvals/claims/{id}/approve` | `{ note }` | `Claim` |
| POST | `approvals/claims/{id}/reject` | `{ note }` (wajib) | `Claim` |
| GET | `notifications` | – | `AppNotification[]` |
| GET | `notifications/unread-count` | – | `{ count }` |
| POST | `notifications/{id}/read` | – | 200/204 |
| POST | `notifications/read-all` | – | 200/204 |
| POST | `devices` | `{ token, platform, appVersion, deviceModel }` | 200/204 |
| DELETE | `devices/{token}` | – | 200/204 |
| GET | `payslips?year=` | – | `Payslip[]` |
| GET | `announcements` | – | `Announcement[]` |

- `401` → aplikasi otomatis logout dan kembali ke halaman login.
- Error bisnis (4xx/5xx) sebaiknya mengembalikan `{ "message": "..." }`; pesan itu yang ditampilkan ke pengguna.
- `Employee` perlu field `isManager`; field `employeeId/employeeName/employeeNo/employeePosition/decidedAt` pada `LeaveRequest` dipakai layar persetujuan. Server wajib memastikan atasan hanya bisa memproses pengajuan bawahannya.
- Validasi geofence (radius kantor), saldo cuti, dan workflow approval sebaiknya tetap dilakukan di server.

## Setup Push Notification

Kode sisi aplikasi sudah lengkap. Tanpa konfigurasi di bawah, aplikasi tetap berjalan normal: push dilewati dan **pusat notifikasi in-app tetap berfungsi**.

### Android (Firebase Cloud Messaging)
1. Buat project di [Firebase Console](https://console.firebase.google.com) → *Add app* → Android, package name **`com.perusahaan.essapp`** (samakan dengan `ApplicationId` di `.csproj`).
2. Unduh `google-services.json` → taruh di `Platforms/Android/google-services.json`. Build otomatis mengikutkannya.
3. Server mengirim push lewat **FCM HTTP v1 API** memakai *service account* (Project settings › Service accounts).
4. Uji cepat: Firebase Console › Messaging › *Send test message* → tempel token dari log Debug `[Push] Token: ...`.

### iOS (APNs langsung)
1. Apple Developer › Identifiers › App ID `com.perusahaan.essapp` → aktifkan **Push Notifications**, buat ulang provisioning profile.
2. Buat **APNs Auth Key (.p8)** (Keys › +) – simpan Key ID & Team ID untuk server.
3. `Platforms/iOS/Entitlements.plist` sudah berisi `aps-environment = development`; ganti ke `production` untuk TestFlight/App Store.
4. Push tidak bisa diterima di simulator lama; uji di perangkat fisik.
5. Token yang dikirim ke server adalah **device token APNs (hex)**, bukan token FCM. Server mengirim ke `api.push.apple.com` (atau `api.sandbox.push.apple.com` untuk development).
   *Alternatif:* bila ingin satu jalur lewat FCM untuk iOS juga, unggah key .p8 ke Firebase dan tambahkan SDK Firebase iOS – lalu ganti implementasi iOS di `PushNotificationService`.

### Format payload yang diharapkan aplikasi
Field kustom **`type`** dan **`refId`** menentukan halaman tujuan saat notifikasi diketuk (lihat `Models/Notification.cs`):

| type | refId | Penerima | Dibuka ke |
|---|---|---|---|
| `leave_status` | leaveId | pemohon | tab Cuti |
| `leave_approval` | leaveId | atasan | detail persetujuan cuti |
| `claim_status` | claimId | pemohon | detail klaim |
| `claim_approval` | claimId | atasan | detail klaim (mode atasan) |
| `announcement` | id | semua | Beranda |

**FCM (Android)** – disarankan *data-only* agar tampilan konsisten di foreground & background:
```json
{
  "message": {
    "token": "<fcm-token>",
    "android": { "priority": "high" },
    "data": { "type": "claim_status", "refId": "512", "title": "Klaim disetujui", "body": "Klaim Rawat Jalan Rp350.000 disetujui." }
  }
}
```

**APNs (iOS)**:
```json
{
  "aps": { "alert": { "title": "Klaim disetujui", "body": "Klaim Rawat Jalan Rp350.000 disetujui." }, "sound": "default", "badge": 1 },
  "type": "claim_status",
  "refId": "512"
}
```

### Alur di server
1. Saat login, aplikasi memanggil `POST devices` → simpan `(employeeId, token, platform)`; satu karyawan bisa punya banyak perangkat.
2. Saat event terjadi (pengajuan baru, disetujui/ditolak, dibayar): simpan baris di tabel notifikasi **dan** kirim push ke semua token karyawan tujuan.
3. Hapus token yang dibalas FCM `UNREGISTERED` / APNs `410 Unregistered`.
4. Saat logout aplikasi memanggil `DELETE devices/{token}`.

> Mode mock sudah mensimulasikan langkah 2 (lihat `Notify()` di `MockEssApiService`): ajukan klaim sebagai `EMP001`, lalu login `MGR001` → lonceng di Beranda menampilkan notifikasi baru.

## Pengembangan lanjutan

- Unduh slip gaji PDF dari server
- Selfie saat clock-in untuk verifikasi kehadiran
