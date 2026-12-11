# ESS Mobile — Employee Self Service (.NET MAUI)

Aplikasi Employee Self Service lintas platform (Android, iOS, Windows) berbasis **.NET 10 MAUI** dengan pola **MVVM** (CommunityToolkit.Mvvm). Backend resminya adalah **FrogFramework** ([frogframe](https://github.com/frogframework-admin/frogframe)), API **ESS v1** (`/api/auth/*` dan `/api/ess/v1/*`).

> Panduan API sisi server: `docs/guides/ess-mobile-api.md` di repo frogframe.
> Daftar fitur yang belum didukung backend: [`docs/backend-endpoint-gap.md`](../docs/backend-endpoint-gap.md).

## Status fitur

Dua mode berjalan lewat `AppSettings.UseMockApi`:

- **Mock** (`true`): semua fitur berjalan dengan data contoh di memori, tanpa server.
- **HTTP** (`false`): terhubung ke backend FrogFrame. Beberapa fitur belum punya endpoint (lihat kolom Backend).

| Modul | Fungsi | Backend FrogFrame (mode HTTP) |
|---|---|---|
| **Login** | NIK/email + password, token di SecureStorage, auto-login | ✅ `POST /api/auth/login` + `POST /api/auth/refresh` (sesi diperpanjang otomatis, lihat Sesi & refresh token) |
| **Beranda** | Status absensi hari ini, sisa cuti, pengajuan menunggu, gaji bersih terakhir | ✅ `GET /api/ess/v1/home` |
| **Absensi** | Clock-in/out dengan GPS, riwayat per bulan | ✅ `POST /attendance/punches`, `GET /attendance` |
| **Cuti** | Saldo, riwayat, ajukan, batalkan | ✅ `/leave/types`, `/leave/applications`, `/withdraw` |
| **Persetujuan Tim** *(atasan)* | Setujui/tolak cuti dan klaim bawahan | ✅ `LeaveApplication` dan `ExpenseClaim`; jenis dokumen lain di inbox belum ditampilkan. Riwayat persetujuan tidak tersedia |
| **Klaim Reimbursement** | Ajukan klaim + bukti, daftar, detail, batalkan, persetujuan atasan | ✅ `/expense-claims/*` (perlu backend dengan endpoint klaim). Kartu plafon tahunan tidak tampil: server hanya punya batas per item |
| **Lembur** | Ajukan lembur (tanggal, durasi 0,5–12 jam, alasan), daftar, batalkan | ✅ `/overtime`. Jenis hari dikirim; proyek belum (tidak ada pencarian proyek di API); persetujuan atasan lewat tab **Lainnya** di Persetujuan Tim |
| **Koreksi Absensi** | Ajukan koreksi (lupa absen atau jam salah), daftar dengan jam tercatat vs diajukan, batalkan | ✅ `/attendance/corrections` dengan lampiran foto/PDF (maks 5 MB, `POST /files/AttendanceCorrection/attachment`); persetujuan lewat tab **Lainnya** |
| **Tukar Shift** | Ajukan ke rekan (kode karyawan), terima/tolak permintaan rekan, tarik permintaan | ✅ `/shift-swaps`. Rekan dipilih dengan mengetik kode karyawan (belum ada pencarian karyawan di API). Keputusan atasan lewat tab **Lainnya** |
| **Pengumuman** | Daftar di Beranda, tombol "Saya sudah baca" untuk pengumuman wajib | ✅ `/announcements` (perlu backend dengan endpoint ini) |
| **Foto bukti absen** | Bila HR menyalakan `ess_require_photo`, kamera dibuka sebelum absen; foto dikompres ≤ 900 KB dan diunggah setelah absen tercatat | ✅ `POST /attendance/punches/{id}/photo`. Server belum memaksa foto (hanya mengumumkan kebijakan); pemaksaan ada di aplikasi |
| **Slip Gaji** | Daftar, rincian komponen, unduh/bagikan PDF | ✅ `GET /payslips`, `/payslips/{name}`, PDF dari `pdfUrl` (`/api/print/Payslip/{name}/pdf`; pastikan endpoint cetak menerima token Bearer ESS) |
| **Sasaran (OKR)** | Sasaran saya, tim langsung, dan perusahaan; detail dengan key result dan progres; check-in nilai, tonggak, keyakinan, dan catatan pada sasaran sendiri | ✅ `GET /goals?scope=`, `GET /goals/{name}`, `PUT /goals/{name}/key-results/{index}` (progres dihitung server). Membuat sasaran dan mengubah bobot tetap di web |
| **Feedback 360** | Isi penilaian sebagai penilai (skor 1–5, komentar, simpan draf, kirim) dan lihat hasil sendiri setelah siklus ditutup | ✅ `GET /feedback/requests`, `GET/PUT /feedback/requests/{name}`, `GET /feedback/results` |
| **Perubahan Biodata** | Ajukan perubahan kolom tunggal (kontak, alamat, status kawin/PTKP, NIK/NPWP/BPJS) dengan alasan dan lampiran; tarik pengajuan | ✅ `GET /profile/biodata`, `GET/POST /profile/change-requests`, `…/withdraw`, `POST /files/BiodataChangeRequest/attachment`. Kolom tabel (rekening, tanggungan, kontak darurat, dokumen identitas) belum bisa diedit |
| **Jadwal Kerja** | Jadwal bulanan, preferensi shift (lebih suka / dihindari / tidak bisa) | ✅ `GET /schedules?month=`, `GET/POST /shift-preferences`. Pilihan jenis shift belum ada (preferensi berlaku untuk semua shift); preferensi tidak bisa dihapus dari aplikasi |
| **Anti-curang absen** | Mengirim akurasi GPS, penanda GPS palsu, dan tebakan ponsel root/jailbreak | ✅ Server menolak GPS palsu (bawaan), menandai lompatan lokasi mustahil dan ponsel root (bisa diubah jadi menolak di HR Settings). Deteksi root hanya tebakan |
| **Persetujuan Tim** | Tab Cuti, Klaim, **Lainnya** (lembur, koreksi, tukar shift, dll.) dengan Menunggu dan Riwayat | ✅ `/approvals`, `/approvals/history`. Riwayat = permintaan yang baru diputuskan oleh peran Anda, bukan audit tindakan pribadi |
| **Notifikasi** | Pusat notifikasi in-app + push FCM/APNs | ✅ in-app lewat `/notifications/*`; token perangkat terdaftar lewat `/devices`. Push ke HP baru sampai setelah server memasang pengirim FCM/APNs |
| **Pengumuman** | Pengumuman di Beranda | ❌ Belum ada endpoint ESS (doctype `Announcement` sudah ada di backend) |
| **Profil** | Data kepegawaian; ubah telepon & alamat | ✅ `/me`; perubahan lewat `POST /profile/change-requests` (menunggu persetujuan HR, tidak langsung berubah) |

## Menjalankan

Prasyarat: .NET 10 SDK + workload MAUI (`dotnet workload install maui`), serta Android SDK / Xcode sesuai target.

```bash
cd EssApp
dotnet build -t:Run -f net10.0-android                 # Android emulator/perangkat
dotnet build -t:Run -f net10.0-ios                     # iOS (di Mac)
dotnet build -t:Run -f net10.0-windows10.0.19041.0     # Windows
```

Atau buka `EssApp.csproj` di Visual Studio lalu pilih target dan tekan F5.

## Konfigurasi (`AppSettings.cs`)

| Setelan | Fungsi |
|---|---|
| `UseMockApi` | `true` = data contoh di memori; `false` = backend FrogFrame |
| `ApiBaseUrl` | Base URL backend, harus diakhiri `/` (contoh `http://192.168.x.x:5080/`) |
| `WorkStartTime` | Jam masuk kerja untuk penanda terlambat (mode mock) |

Catatan konfigurasi:

- Nilai default di repo adalah alamat LAN development. **Ganti sebelum rilis** dan pakai **HTTPS**.
- `AndroidManifest.xml` memiliki `usesCleartextTraffic="true"` agar bisa memakai HTTP saat development. Matikan untuk build rilis.
- Bila `ApiBaseUrl` memakai port `5080` dan host bukan `localhost`, `HttpEssApiService` mengirim header `Host: localhost:5080`. Ini penyesuaian untuk server development, bukan untuk produksi.

## Mode HTTP: akun & alur

Login memakai akun pengguna FrogFrame (username = email kerja, bila fitur *Create a user account when an employee is created* aktif) yang sudah terhubung ke data karyawan (claim `employee`). Akun tanpa karyawan terkait akan ditolak server (403).

Absensi dikirim dengan: `id` (UUID, kunci idempotensi), `type` (`in`/`out`), koordinat GPS, `deviceId` (disimpan di penyimpanan aman), `deviceInfo`, `appVersion`, dan `deviceTime`. Server dapat menolak atau menandai punch (geofence, perangkat tidak terdaftar, terlalu cepat, dst.); pesan penolakan ditampilkan ke pengguna.

## Mode Mock: akun demo

Mode mock aktif bila `UseMockApi => true`. Password semua akun adalah `password`.

| NIK | Nama | Peran |
|---|---|---|
| `MGR001` | Siti Rahmawati | Atasan, melihat menu Persetujuan |
| `EMP001` | Budi Santoso | Karyawan |
| `EMP002` | Dewi Lestari | Karyawan (cutinya bentrok dengan Budi → contoh peringatan) |
| `EMP003` | Andi Pratama | Karyawan |

- **Alur cuti**: login `EMP001` → ajukan cuti → logout → login `MGR001` → Beranda › **Tinjau** → setujui/tolak → login lagi sebagai `EMP001` untuk melihat statusnya.
- **Alur klaim**: login `EMP001` → Beranda › **Klaim Biaya** → ajukan klaim + foto → login `MGR001` → Persetujuan Tim › tab **Klaim** → lihat bukti → setujui/tolak.

## Struktur

```
EssApp/
├── AppSettings.cs            ← UseMockApi, ApiBaseUrl, jam masuk kerja
├── MauiProgram.cs            ← registrasi DI (services, viewmodels, pages)
├── AppShell.xaml             ← routing: login + TabBar
├── Models/                   ← Employee, Leave, Attendance, Payslip, Claim, Notification
├── Services/
│   ├── IEssApiService.cs     ← kontrak API aplikasi
│   ├── MockEssApiService.cs  ← data contoh multi-user di memori
│   ├── HttpEssApiService.cs  ← implementasi REST untuk FrogFrame ESS v1 (Bearer token)
│   ├── AuthService.cs        ← login / logout / restore sesi
│   ├── SessionStore.cs       ← SecureStorage + Preferences
│   ├── DialogService.cs
│   └── Push/                 ← registrasi token, router notifikasi, FCM/APNs
├── ViewModels/               ← BaseViewModel (busy + error handling terpusat) & VM tiap halaman
├── Views/                    ← halaman XAML (compiled bindings via x:DataType)
├── Converters/
├── Resources/                ← Colors, Styles, ikon tab (SVG), app icon, splash
└── Platforms/                ← Android, iOS, Windows
```

## Pemetaan endpoint (mode HTTP)

Semua endpoint memakai header `Authorization: Bearer <accessToken>`.

| Aplikasi | Method & endpoint FrogFrame |
|---|---|
| Login | `POST /api/auth/login` `{ userName, password }` → `{ accessToken, expiresIn, refreshToken }` |
| Profil | `GET /api/ess/v1/me`, `GET /api/ess/v1/home` |
| Ubah kontak | `POST /api/ess/v1/profile/change-requests` (kategori *Contact & address*, `submit: true`) |
| Jenis & saldo cuti | `GET /api/ess/v1/leave/types` |
| Riwayat cuti | `GET /api/ess/v1/leave/applications?year=` |
| Ajukan cuti | `POST /api/ess/v1/leave/applications` |
| Batalkan cuti | `POST /api/ess/v1/leave/applications/{name}/withdraw` |
| Clock in/out | `POST /api/ess/v1/attendance/punches` |
| Riwayat absensi | `GET /api/ess/v1/attendance?from=&to=` |
| Slip gaji | `GET /api/ess/v1/payslips?year=` |
| Inbox persetujuan | `GET /api/ess/v1/approvals` (disaring ke `LeaveApplication`) |
| Detail persetujuan | `GET /api/ess/v1/approvals/LeaveApplication/{name}` |
| Setujui / tolak | `POST /api/ess/v1/approvals/LeaveApplication/{name}/approve` \| `reject` |
| Jenis biaya | `GET /api/ess/v1/expense-claims/types` |
| Unggah bukti klaim | `POST /api/ess/v1/expense-claims/receipts` (multipart, field `file`) |
| Ajukan klaim | `POST /api/ess/v1/expense-claims` |
| Daftar & detail klaim | `GET /api/ess/v1/expense-claims`, `GET /api/ess/v1/expense-claims/{name}` |
| Batalkan klaim | `POST /api/ess/v1/expense-claims/{name}/withdraw` |
| Lembur | `GET/POST /api/ess/v1/overtime`, `POST /api/ess/v1/overtime/{name}/withdraw` |
| Koreksi absensi | `GET/POST /api/ess/v1/attendance/corrections`, `POST …/{name}/withdraw` |
| Lampiran koreksi | `POST /api/ess/v1/files/AttendanceCorrection/attachment` (multipart, field `file`) |
| Tukar shift | `GET/POST /api/ess/v1/shift-swaps`, `POST /api/ess/v1/shift-swaps/{name}/accept\|decline\|withdraw` |
| Foto bukti absen | `POST /api/ess/v1/attendance/punches/{id}/photo` (multipart, field `photo`, JPEG/PNG/WebP ≤ 1 MB) |
| Slip gaji (rincian, PDF) | `GET /api/ess/v1/payslips/{name}`, `GET /api/print/Payslip/{name}/pdf` |
| Jadwal & preferensi | `GET /api/ess/v1/schedules?month=yyyy-MM`, `GET/POST /api/ess/v1/shift-preferences` |
| Pengumuman | `GET /api/ess/v1/announcements`, `POST …/{name}/acknowledge` |
| Persetujuan lain & riwayat | `GET /api/ess/v1/approvals`, `GET …/approvals/history`, `GET\|POST …/approvals/{doctype}/{name}[/approve\|reject]` |
| Persetujuan klaim | `GET /api/ess/v1/approvals` (disaring `ExpenseClaim`), `GET …/approvals/ExpenseClaim/{name}`, `POST …/approve` \| `reject` |
| Notifikasi | `GET /api/ess/v1/notifications`, `GET …/notifications/unread-count`, `POST …/notifications/{id}/read`, `POST …/notifications/read-all` |
| Perangkat push | `POST /api/ess/v1/devices`, `DELETE /api/ess/v1/devices/{token}` |

### Sesi & refresh token

- Login menyimpan `accessToken` (berlaku 1 jam) dan `refreshToken` (30 hari, setelan server `Ess:RefreshTokenDays`) di `SecureStorage`.
- Sebelum setiap request, bila sisa umur access token kurang dari 5 menit, aplikasi memanggil `POST /api/auth/refresh`. Bila server tetap membalas `401`, aplikasi me-refresh sekali lalu mengulang request yang sama.
- Server merotasi refresh token, jadi kedua token baru disimpan dan yang lama dibuang. Refresh berjalan satu per satu (lock), sehingga beberapa request bersamaan tidak memakai refresh token yang sama dua kali.
- Refresh dijawab `400/401` (kedaluwarsa, password diganti, akun nonaktif) → sesi berakhir dan pengguna kembali ke login. Gagal karena jaringan/server → sesi tetap tersimpan dan pengguna tidak dipaksa login ulang.
- Saat aplikasi dibuka lagi dengan access token yang sudah habis tetapi refresh token masih ada, sesi dianggap valid dan diperbarui pada request pertama.

### Klaim: pemetaan jenis biaya

Aplikasi punya lima jenis tetap (Rawat Jalan, Kacamata, Pelatihan & Sertifikasi, Perjalanan Dinas, Lainnya), sedangkan jenis biaya di server adalah master data (`ExpenseClaimType`). Saat mengajukan klaim, aplikasi mencocokkan jenis pilihan dengan nama jenis di server (nama sama, atau mengandung kata kunci seperti *rawat*, *kacamata*, *pelatihan*, *transport*/*travel*; "Lainnya" dicocokkan dengan *Other*/*Lainnya*). Bila tidak ada yang cocok, pengguna melihat pesan beserta daftar jenis yang tersedia. Pastikan master data server memuat nama yang sesuai.

Satu klaim di aplikasi = satu baris biaya di server. Keterangan dipotong 140 karakter untuk judul klaim (`purpose`); teks lengkap disimpan di baris biaya.

### Id dokumen & notifikasi

Server memakai nama dokumen (mis. `EXP-2026-000012`); aplikasi memakai Id angka turunan nama itu (`EssIds.Stable`). Nilai `refId` pada push/notifikasi berupa nama dokumen dan diubah ke Id yang sama oleh `NotificationRouter`, sehingga ketukan notifikasi membuka dokumen yang benar, juga saat aplikasi baru dibuka.

Aturan error dari server: `401` → sesi tidak valid, aplikasi kembali ke login; `422` → pesan validasi bisnis ditampilkan; `429` → terlalu banyak permintaan.

## Setup Push Notification

> Aplikasi mendaftarkan token ke server (`POST /devices`) dan backend mengirim push lewat FCM/APNs bila kredensialnya diisi di server (`Ess:Push:*`, lihat panduan ESS bagian 15 di repo frogframe). Tanpa kredensial, pusat notifikasi in-app tetap berfungsi dan push dilewati.

### Android (Firebase Cloud Messaging)
1. Buat project di [Firebase Console](https://console.firebase.google.com) → *Add app* → Android, package name **`com.perusahaan.essapp`** (samakan dengan `ApplicationId` di `EssApp.csproj`).
2. Unduh `google-services.json` → taruh di `Platforms/Android/google-services.json` (jangan di-commit; build otomatis mengikutkannya bila ada).
3. Server mengirim push lewat **FCM HTTP v1 API** memakai *service account* (`Ess:Push:Fcm:ServiceAccountFile` di backend; project Firebase harus sama dengan `google-services.json`).
4. Uji cepat: Firebase Console › Messaging › *Send test message* → tempel token dari log Debug `[Push] Token: ...`.

### iOS (APNs)
1. Apple Developer › Identifiers › App ID `com.perusahaan.essapp` → aktifkan **Push Notifications**, buat ulang provisioning profile.
2. Buat **APNs Auth Key (.p8)**, simpan Key ID & Team ID untuk server (`Ess:Push:Apns:*`; jangan di-commit). `Apns:Production=false` untuk build development.
3. `Platforms/iOS/Entitlements.plist` berisi `aps-environment = development`; ganti ke `production` untuk TestFlight/App Store.
4. Uji di perangkat fisik. Token yang dikirim ke server adalah device token APNs (hex), bukan token FCM.

### Format payload yang diharapkan aplikasi
Field kustom **`type`** dan **`refId`** menentukan halaman tujuan saat notifikasi diketuk (lihat `Models/Notification.cs`):

Server mengirim `refId` berupa nama dokumen (mis. `EXP-2026-000012`); aplikasi menerima nama dokumen maupun Id angka. Selain tipe di bawah, server memakai `approval` dan `info`, yang membuka pusat notifikasi.

| type | refId | Penerima | Dibuka ke |
|---|---|---|---|
| `leave_status` | leaveId | pemohon | tab Cuti |
| `leave_approval` | leaveId | atasan | detail persetujuan cuti |
| `claim_status` | claimId | pemohon | detail klaim |
| `claim_approval` | claimId | atasan | detail klaim (mode atasan) |
| `announcement` | id | semua | Beranda |

Contoh FCM (data-only):
```json
{ "message": { "token": "<fcm-token>", "android": { "priority": "high" },
  "data": { "type": "leave_status", "refId": "512", "title": "Cuti disetujui", "body": "Cuti tahunan 12-14 Des disetujui." } } }
```

## Catatan & pekerjaan lanjutan

- **Data punch masih tetap.** `accuracy` dikirim 15 m dan `isMockLocation` selalu `false`; seharusnya diambil dari hasil GPS sungguhan agar kebijakan HR (deteksi lokasi palsu, akurasi rendah) bekerja.
- **Fitur ESS v1 backend yang belum ada di aplikasi**: registrasi wajah, feedback 360, detail/PDF slip gaji, unggah lampiran. Rinciannya ada di `docs/backend-endpoint-gap.md`.
- Unduh slip gaji PDF, selfie saat clock-in.
