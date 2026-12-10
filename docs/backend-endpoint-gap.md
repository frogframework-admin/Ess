# Endpoint Gap: ESS Mobile ↔ FrogFramework

Updated Dec 10, 2026 after claim, notification, push device, and FCM/APNs sender endpoints were added to `frogframe` (ESS guide sections 14–16) and wired up in the mobile app. Based on code inspection; not yet tested end-to-end against a running server.

## 1. Connected

`POST /api/auth/login`, `POST /api/auth/refresh`, `GET /me`, `GET /home`, `GET /leave/types`, `GET|POST /leave/applications`, `POST /leave/applications/{name}/withdraw`, `POST /attendance/punches`, `GET /attendance`, `GET /payslips`, `GET /approvals` (leave and claims), `GET /approvals/{doctype}/{name}`, `POST /approvals/{doctype}/{name}/{decision}`, `POST /profile/change-requests`, `GET /expense-claims/types`, `POST /expense-claims/receipts`, `GET|POST /expense-claims`, `GET /expense-claims/{name}`, `POST /expense-claims/{name}/withdraw`, `GET /notifications`, `GET /notifications/unread-count`, `POST /notifications/{id}/read`, `POST /notifications/read-all`, `POST /devices`, `DELETE /devices/{token}`.

## 2. Needed by the app, not yet available

| Need | Current State | Proposal |
|---|---|---|
| **Mobile push delivery** | FCM (Android) and APNs (iOS) senders exist on the backend (`EssPushSender`) and activate when `Ess:Push:*` credentials are configured | Configure credentials on the server: Firebase service account file, plus Apple `.p8` key + KeyId + TeamId + BundleId (ESS guide section 15). Without these, push delivery is skipped |
| **Annual claim limit** | Not present in data. `ExpenseClaimType` only has `max_amount_per_item`; the expense types endpoint returns `maxAmountPerItem` and `claimedThisYear` | Decide the limit source (new field on expense claim type or per grade). The app can then display limit cards |
| **Announcements** | `Announcement` doctype exists, but there is no ESS route | `GET /announcements` and `POST /announcements/{name}/acknowledge` |
| **Manager approval history** | `GET /approvals` only returns the pending queue | `GET /approvals/history` |
| **Teammates on leave on the same dates** | Not included in approval details | Optional: `teamConflicts` in leave approval details |
| **Claim rejection reason** | Reason only exists in workflow comments, not as a field in the claim response | Include the latest decision comment in the claim response |
| **Expense types matching the app** | The app has 5 fixed types matched by name on the server | Create `ExpenseClaimType` masters named Medical / Rawat Jalan, Optical / Kacamata, Training, Business Travel, Other, or update the app to use the server-provided list |

## 3. Available on backend, not yet used by the app

`GET /payslips/{name}` (and PDF), `GET /schedules`, `GET/POST /shift-preferences`, `GET/POST /shift-swaps…`, `POST /attendance/punches/{id}/photo`, `GET/POST /face…`, `GET /profile/biodata`, `GET /profile/change-requests`, `POST /files/{doctype}/{field}`, `GET/PUT /feedback/…`. The `/approvals` inbox also includes overtime, attendance corrections, shift swaps, face registrations, biodata changes, and advances; the app currently displays leave and claims. Overtime and attendance corrections are wired for self-service submission, but their manager/HR approvals are not yet in the app; correction attachments (`POST /files/AttendanceCorrection/attachment`), overtime `dayType`, and `project` are not yet sent either.

## 4. Minor mismatches

- Punch data: `accuracy` is hardcoded to `15.0` and `isMockLocation` is always `false` in `SubmitPunchAsync`; populate these from actual GPS readings.
- Phone/address updates from Profile create a *change request* that requires HR approval.
- Manager claim approval moves the claim to Finance verification (rather than final approval); app copy has been kept neutral.
