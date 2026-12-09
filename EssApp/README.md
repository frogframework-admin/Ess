# ESS Mobile — Employee Self Service (.NET MAUI)

Cross-platform Employee Self Service app (Android, iOS, Windows) built with **.NET 10 MAUI** using the **MVVM** pattern (CommunityToolkit.Mvvm).

## Features

| Module | Functionality |
|---|---|
| **Login** | Employee ID/email + password login, token stored in SecureStorage, auto-login when session is still valid |
| **Home** | Greeting, today's attendance status, leave balance, pending requests, latest net pay, announcements |
| **Attendance** | Live clock, GPS clock-in/clock-out, late detection, monthly history + summary |
| **Leave** | Balance per leave type, color-coded request history, submit leave (automatic working day calculation), cancel request |
| **Payslips** | Payslip list by year, earnings/deductions details, share summary |
| **Expense Claims** | Annual limit per type (progress bar), submit claim with camera/gallery photo or PDF (max 5 MB), limit & 90-day validation, status Pending → Approved → Paid with payroll, cancel claim |
| **Team Approvals** *(managers)* | Two categories: **Leave** and **Claims**. Team inbox (Pending/History), quick approve from list, detail view with requester balance & conflicting team leaves, rejection requires reason |
| **Notifications** | Push notifications (Android FCM, iOS APNs) on leave/claim updates; tap notification → deep-link to target page; in-app notification center with bell badge, mark all read |
| **Profile** | Employment details, tenure, edit phone & address, sign out |

## Running

Prerequisites: .NET 10 SDK + MAUI workloads (`dotnet workload install maui`), plus Android SDK / Xcode for your target platform.

```bash
cd EssApp
dotnet build -t:Run -f net10.0-android               # Android emulator/device
dotnet build -t:Run -f net10.0-ios                   # iOS (on Mac)
dotnet build -t:Run -f net10.0-windows10.0.19041.0   # Windows
```

Or open `EssApp.csproj` / `EssApp.slnx` in Visual Studio 2022/2026, select a target, and press F5.

**Demo accounts** (when `AppSettings.UseMockApi` is `true`, password for all is `password`):

| ID | Name | Role |
|---|---|---|
| `MGR001` | Siti Rahmawati | Manager — sees Team Approvals menu |
| `EMP001` | Budi Santoso | Employee |
| `EMP002` | Dewi Lestari | Employee (overlapping leave with Budi → conflict warning example) |
| `EMP003` | Andi Pratama | Employee |

## Structure

```
EssApp/
├── AppSettings.cs            ← UseMockApi, ApiBaseUrl, work start time
├── MauiProgram.cs            ← DI registration (services, viewmodels, pages)
├── AppShell.xaml             ← routing: login + 5-tab TabBar
├── Models/                   ← Employee, Leave*, AttendanceRecord, Payslip, Announcement
├── Services/
│   ├── IEssApiService.cs     ← API contract
│   ├── MockEssApiService.cs  ← in-memory demo data
│   ├── HttpEssApiService.cs  ← REST implementation (FrogFrame ESS v1 / Bearer token)
│   ├── AuthService.cs        ← login / logout / session restore
│   ├── SessionStore.cs       ← SecureStorage + Preferences
│   └── DialogService.cs
├── ViewModels/               ← BaseViewModel (centralized busy + error handling) & page VMs
├── Views/                    ← XAML pages (compiled bindings via x:DataType)
├── Converters/
├── Resources/                ← Colors, Styles, tab icons (SVG), app icon, splash
└── Platforms/                ← Android, iOS, Windows
```

## Connecting to Backend

1. In `AppSettings.cs`, set `UseMockApi => false` and set `ApiBaseUrl` to your FrogFrame server URL.
2. `HttpEssApiService.cs` integrates with FrogFrame `/api/auth/login` and `/api/ess/v1/*` endpoints.

## Push Notification Setup

App-side code is ready. Without the configuration below, the app runs normally: push is skipped and the **in-app notification center** still works.

### Android (Firebase Cloud Messaging)
1. Create a project in [Firebase Console](https://console.firebase.google.com) → *Add app* → Android, package name **`com.perusahaan.essapp`**.
2. Download `google-services.json` and place it at `Platforms/Android/google-services.json`.

### iOS (Direct APNs)
1. Enable **Push Notifications** for App ID `com.perusahaan.essapp` in Apple Developer and regenerate the provisioning profile.
2. Create an **APNs Auth Key (.p8)** for the server.
3. Update `aps-environment` in `Platforms/iOS/Entitlements.plist` to `production` for TestFlight/App Store.
