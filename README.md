# ESS Mobile (EssApp)

A cross-platform **Employee Self Service (ESS)** application for **Android**, **iOS**, and **Windows**, built with **.NET 10 MAUI** and the **MVVM** pattern (`CommunityToolkit.Mvvm`). The app is designed to connect to the **FrogFramework** ([frogframe](https://github.com/frogframework-admin/frogframe)) backend via the **ESS v1** API (`/api/auth/*` and `/api/ess/v1/*`), and also includes an in-memory mock mode for server-free development and demos.

---

## Key Features

- **Authentication & Session Management**: Sign in with employee ID or work email and password, secure token storage via `SecureStorage`, and automatic refresh token rotation.
- **Home & Announcements**: Overview of today's attendance status, remaining leave balance, pending requests, latest net pay, and company announcements (including read acknowledgments).
- **Attendance & Anti-Fraud**:
  - GPS-based clock in / clock out with accuracy, mock-GPS indicator, and root/jailbreak estimation signals.
  - Attendance photo capture (automatically compressed) when the `ess_require_photo` policy is enabled.
  - On-device face recognition using ONNX models (**YuNet** + **SFace**).
  - Attendance correction requests with photo/PDF attachments.
- **Leave, Overtime & Work Schedule**:
  - Leave balances, history, requests, and withdrawals.
  - Overtime requests and a **Who Is Away** view for team visibility.
  - Monthly work schedules, shift preferences, and peer-to-peer shift swaps.
- **Expense Claims**: Submit claims with receipt uploads, track status, and withdraw pending requests.
- **Payslips**: Browse payslips, view itemized details, and download or share PDFs.
- **Performance & Profile**:
  - **Goals (OKR)**: View personal, team, and company goals and submit key result check-ins.
  - **360 Feedback**: Complete evaluations as a reviewer (save draft & submit) and view personal results.
  - **Personal Data & Face Registration**: Submit biodata change requests and register facial templates.
- **Team Approvals (Manager)**: Review and approve/reject leave requests, expense claims, overtime, attendance corrections, and shift swaps, with approval history.
- **Notifications**: In-app notification center and push notifications (**FCM** for Android, **APNs** for iOS).

---

## Tech Stack

- **Framework**: .NET 10 MAUI (Android, iOS, Windows)
- **Architecture**: MVVM (`CommunityToolkit.Mvvm`)
- **UI & Graphics**: XAML (compiled bindings), `SkiaSharp`
- **Camera & On-Device AI**: `Camera.MAUI`, `Microsoft.ML.OnnxRuntime` (YuNet & SFace)
- **Push Notifications**: `Xamarin.Firebase.Messaging` (Android), APNs (iOS)

---

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- MAUI workload:
  ```bash
  dotnet workload install maui
  ```
- Android SDK (for Android targets) or Xcode on macOS (for iOS targets).

---

## Getting Started

### 1. (Optional) Download Face Recognition Models

To enable on-device face recognition, download the ONNX models (YuNet & SFace) into `EssApp/Resources/Raw/models/`:

```powershell
# Windows (PowerShell)
./scripts/download-face-models.ps1
```

```bash
# macOS / Linux
./scripts/download-face-models.sh
```

> Without these model files, the app still runs normally; attendance photos are sent to the server without local face-matching scores.

### 2. Run via .NET CLI

```bash
cd EssApp
dotnet build -t:Run -f net10.0-android                 # Android emulator / device
dotnet build -t:Run -f net10.0-ios                     # iOS (on macOS)
dotnet build -t:Run -f net10.0-windows10.0.19041.0     # Windows
```

Alternatively, open `EssApp/EssApp.csproj` in Visual Studio, select a target platform, and press `F5`.

### 3. Quick Deploy to Android (`deploy-android.ps1`)

From the repository root, use the PowerShell helper script to build, install the APK, forward ADB port `5080`, and launch the app on a USB-connected Android device:

```powershell
./deploy-android.ps1
```

Additional options:

```powershell
./deploy-android.ps1 -CleanInstall
./deploy-android.ps1 -Device <serial> -Configuration Release
./deploy-android.ps1 -SkipBuild
```

---

## Configuration (`EssApp/AppSettings.cs`)

| Setting | Description |
|---|---|
| `UseMockApi` | `true` = in-memory demo mode with sample data; `false` = connect to the FrogFrame backend |
| `ApiBaseUrl` | Base URL for the ESS REST API (must end with `/`, e.g., `http://192.168.x.x:5080/`) |
| `WorkStartTime` | Work start time used to flag late clock-ins in mock mode |

> **Note**: The default `ApiBaseUrl` is intended for local development. Before releasing to production, switch to **HTTPS** and disable `usesCleartextTraffic` in `AndroidManifest.xml`.

### Demo Accounts (Mock Mode)

When `UseMockApi => true`, all demo accounts use the password `password`:

| Employee ID | Name | Role |
|---|---|---|
| `MGR001` | Siti Rahmawati | Manager (has access to Team Approvals) |
| `EMP001` | Budi Santoso | Employee |
| `EMP002` | Dewi Lestari | Employee (overlapping leave example with `EMP001`) |
| `EMP003` | Andi Pratama | Employee |

---

## Repository Structure

```text
EssApp/
├── deploy-android.ps1            # Build, install, & launch APK via ADB
├── docs/
│   └── backend-endpoint-gap.md   # ESS v1 <-> FrogFrame endpoint integration status
├── scripts/
│   ├── download-face-models.ps1  # ONNX model downloader (Windows)
│   └── download-face-models.sh   # ONNX model downloader (Linux/macOS)
├── tools/                        # Supporting utilities (e.g., font builder)
└── EssApp/                       # Main .NET MAUI project
    ├── AppSettings.cs            # Mock/HTTP mode & base URL configuration
    ├── MauiProgram.cs            # Dependency Injection registration
    ├── AppShell.xaml             # Page routing & TabBar
    ├── Models/                   # Application data models
    ├── Services/                 # API services (Mock & HTTP), Auth, Push, Face
    ├── ViewModels/               # MVVM ViewModels
    ├── Views/                    # XAML pages
    ├── Converters/               # Value converters
    ├── Resources/                # Icons, fonts, images, styles, & ONNX assets
    └── Platforms/                # Android, iOS, & Windows platform code
```

---

## Further Documentation

- Detailed API endpoint mapping, session/token management, and Push Notification setup (FCM & APNs): [`EssApp/README.md`](EssApp/README.md)
- Endpoint gap status between the app and the FrogFrame backend: [`docs/backend-endpoint-gap.md`](docs/backend-endpoint-gap.md)
- License and requirements for the ONNX face recognition models: [`EssApp/Resources/Raw/models/README.md`](EssApp/Resources/Raw/models/README.md)

---

## License

This project is licensed under the **GNU Affero General Public License v3.0 (AGPL-3.0)**. See [`LICENSE`](LICENSE) for full details.
