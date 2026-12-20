# ESS Mobile (EssApp)

Aplikasi **Employee Self Service (ESS)** lintas platform untuk **Android**, **iOS**, dan **Windows** yang dibangun dengan **.NET 10 MAUI** dan pola arsitektur **MVVM** (`CommunityToolkit.Mvvm`). Aplikasi ini dirancang untuk terhubung dengan backend **FrogFramework** ([frogframe](https://github.com/frogframework-admin/frogframe)) melalui API **ESS v1** (`/api/auth/*` dan `/api/ess/v1/*`), serta mendukung mode *mock* untuk pengembangan atau demo tanpa server.

---

## Fitur Utama

- **Autentikasi & Sesi**: Login menggunakan ID/email karyawan dan kata sandi, penyimpanan token aman di `SecureStorage`, serta rotasi *refresh token* otomatis.
- **Beranda & Pengumuman**: Ringkasan status absensi hari ini, sisa cuti, pengajuan tertunda, gaji bersih terakhir, serta pengumuman perusahaan (termasuk konfirmasi baca).
- **Absensi & Anti-Fraud**:
  - *Clock in / clock out* berbasis GPS beserta indikator akurasi, deteksi *mock GPS*, dan estimasi *root/jailbreak*.
  - Foto bukti absensi (kompresi otomatis) saat kebijakan `ess_require_photo` aktif.
  - Pengenalan wajah di perangkat (*on-device*) menggunakan model ONNX (**YuNet** + **SFace**).
  - Pengajuan koreksi absensi beserta lampiran foto/PDF.
- **Cuti, Lembur & Jadwal Kerja**:
  - Cek saldo cuti, riwayat, pengajuan, dan pembatalan cuti.
  - Pengajuan lembur dan daftar rekan tim yang sedang cuti (*Who Is Away*).
  - Jadwal kerja bulanan, preferensi shift, serta tukar shift antar karyawan.
- **Klaim Biaya**: Pengajuan klaim beserta unggah bukti/struk, pelacakan status, dan pembatalan.
- **Slip Gaji**: Daftar slip gaji, rincian komponen, serta unduh/bagikan PDF.
- **Kinerja & Profil**:
  - **Goals (OKR)**: Pantau target pribadi, tim, dan perusahaan serta lakukan *check-in* *key results*.
  - **360 Feedback**: Pengisian evaluasi sebagai penilai (simpan draf & kirim) dan lihat hasil pribadi.
  - **Biodata & Registrasi Wajah**: Pengajuan perubahan data pribadi dan pendaftaran wajah.
- **Persetujuan Tim (Atasan)**: Meninjau dan menyetujui/menolak pengajuan cuti, klaim biaya, lembur, koreksi absensi, dan tukar shift, lengkap dengan riwayat persetujuan.
- **Notifikasi**: Pusat notifikasi dalam aplikasi dan dukungan *push notification* (**FCM** untuk Android, **APNs** untuk iOS).

---

## Teknologi

- **Framework**: .NET 10 MAUI (Android, iOS, Windows)
- **Pola Arsitektur**: MVVM (`CommunityToolkit.Mvvm`)
- **UI & Grafis**: XAML (*compiled bindings*), `SkiaSharp`
- **Kamera & AI**: `Camera.MAUI`, `Microsoft.ML.OnnxRuntime` (YuNet & SFace)
- **Push Notification**: `Xamarin.Firebase.Messaging` (Android), APNs (iOS)

---

## Prasyarat

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Workload MAUI:
  ```bash
  dotnet workload install maui
  ```
- Android SDK (untuk target Android) atau Xcode di macOS (untuk target iOS).

---

## Menjalankan Aplikasi

### 1. (Opsional) Unduh Model Pengenalan Wajah

Jika ingin mengaktifkan pengenalan wajah *on-device*, unduh model ONNX (YuNet & SFace) ke `EssApp/Resources/Raw/models/`:

```powershell
# Windows (PowerShell)
./scripts/download-face-models.ps1
```

```bash
# macOS / Linux
./scripts/download-face-models.sh
```

> Tanpa file model ini, aplikasi tetap berjalan normal; foto absensi dikirim ke server tanpa skor wajah lokal.

### 2. Jalankan via .NET CLI

```bash
cd EssApp
dotnet build -t:Run -f net10.0-android                 # Android emulator / perangkat
dotnet build -t:Run -f net10.0-ios                     # iOS (di macOS)
dotnet build -t:Run -f net10.0-windows10.0.19041.0     # Windows
```

Atau buka `EssApp/EssApp.csproj` di Visual Studio, pilih target platform, lalu jalankan (`F5`).

### 3. Deploy Cepat ke Perangkat Android (`deploy-android.ps1`)

Dari root repositori, tersedia skrip PowerShell untuk membangun, menginstal APK, melakukan *port reverse* ADB (`5080`), dan langsung menjalankan aplikasi di perangkat Android yang terhubung via USB debugging:

```powershell
./deploy-android.ps1
```

Opsi tambahan:

```powershell
./deploy-android.ps1 -CleanInstall
./deploy-android.ps1 -Device <serial> -Configuration Release
./deploy-android.ps1 -SkipBuild
```

---

## Konfigurasi (`EssApp/AppSettings.cs`)

| Pengaturan | Keterangan |
|---|---|
| `UseMockApi` | `true` = mode demo dengan data contoh di memori; `false` = terhubung ke backend FrogFrame |
| `ApiBaseUrl` | Base URL backend REST API ESS (harus diakhiri `/`, contoh `http://192.168.x.x:5080/`) |
| `WorkStartTime` | Jam masuk kerja sebagai acuan status terlambat pada mode *mock* |

> **Catatan**: Nilai default `ApiBaseUrl` ditujukan untuk pengembangan lokal. Sebelum rilis produksi, ganti ke URL **HTTPS** dan matikan `usesCleartextTraffic` pada `AndroidManifest.xml`.

### Akun Demo (Mode Mock)

Jika `UseMockApi => true`, semua akun menggunakan kata sandi `password`:

| ID Karyawan | Nama | Peran |
|---|---|---|
| `MGR001` | Siti Rahmawati | Atasan (memiliki akses menu Persetujuan Tim) |
| `EMP001` | Budi Santoso | Karyawan |
| `EMP002` | Dewi Lestari | Karyawan (contoh cuti bentrok dengan `EMP001`) |
| `EMP003` | Andi Pratama | Karyawan |

---

## Struktur Repositori

```text
EssApp/
├── deploy-android.ps1            # Skrip build, install, & launch APK via ADB
├── docs/
│   └── backend-endpoint-gap.md   # Catatan status integrasi endpoint ESS v1 ↔ FrogFrame
├── scripts/
│   ├── download-face-models.ps1  # Pengunduh model ONNX (Windows)
│   └── download-face-models.sh   # Pengunduh model ONNX (Linux/macOS)
├── tools/                        # Utilitas pendukung (font builder, dll.)
└── EssApp/                       # Proyek utama .NET MAUI
    ├── AppSettings.cs            # Konfigurasi mode mock/HTTP & base URL
    ├── MauiProgram.cs            # Registrasi Dependency Injection
    ├── AppShell.xaml             # Routing halaman & TabBar
    ├── Models/                   # Model data aplikasi
    ├── Services/                 # Layanan API (Mock & HTTP), Auth, Push, Face
    ├── ViewModels/               # ViewModel MVVM
    ├── Views/                    # Halaman XAML
    ├── Converters/               # Value converters
    ├── Resources/                # Ikon, font, gambar, style, & aset ONNX
    └── Platforms/                # Konfigurasi spesifik Android, iOS, & Windows
```

---

## Dokumentasi Lanjutan

- Detail pemetaan endpoint API, manajemen sesi/token, dan panduan setup Push Notification (FCM & APNs): [`EssApp/README.md`](EssApp/README.md)
- Status kesenjangan endpoint antara aplikasi dan backend FrogFrame: [`docs/backend-endpoint-gap.md`](docs/backend-endpoint-gap.md)
- Informasi lisensi dan persyaratan model pengenalan wajah ONNX: [`EssApp/Resources/Raw/models/README.md`](EssApp/Resources/Raw/models/README.md)

---

## Lisensi

Proyek ini dilisensikan di bawah **GNU Affero General Public License v3.0 (AGPL-3.0)**. Lihat berkas [`LICENSE`](LICENSE) untuk detail lengkap.
