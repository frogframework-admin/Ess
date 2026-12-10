# Gap Endpoint: ESS Mobile ↔ FrogFramework

Diperbarui 10 Des 2026 setelah endpoint klaim, notifikasi, perangkat push, dan pengirim FCM/APNs ditambahkan ke frogframe (panduan ESS bagian 14–16) dan disambungkan di aplikasi. Berdasarkan pembacaan kode; belum diuji dengan menjalankan server.

## 1. Sudah tersambung

`POST /api/auth/login`, `POST /api/auth/refresh`, `GET /me`, `GET /home`, `GET /leave/types`, `GET|POST /leave/applications`, `POST /leave/applications/{name}/withdraw`, `POST /attendance/punches`, `GET /attendance`, `GET /payslips`, `GET /approvals` (cuti dan klaim), `GET /approvals/{doctype}/{name}`, `POST /approvals/{doctype}/{name}/{decision}`, `POST /profile/change-requests`, `GET /expense-claims/types`, `POST /expense-claims/receipts`, `GET|POST /expense-claims`, `GET /expense-claims/{name}`, `POST /expense-claims/{name}/withdraw`, `GET /notifications`, `GET /notifications/unread-count`, `POST /notifications/{id}/read`, `POST /notifications/read-all`, `POST /devices`, `DELETE /devices/{token}`.

## 2. Dibutuhkan aplikasi, belum ada

| Kebutuhan | Kondisi | Usulan |
|---|---|---|
| **Pengiriman push ke HP** | Pengirim FCM (Android) dan APNs (iOS) sudah ada di backend (`EssPushSender`) dan aktif bila kredensial `Ess:Push:*` diisi | Isi kredensial di server: file service account Firebase, serta key `.p8` + KeyId + TeamId + BundleId Apple (panduan ESS bagian 15). Tanpa itu pengiriman dilewati |
| **Plafon klaim tahunan** | Tidak ada di data. `ExpenseClaimType` hanya punya `max_amount_per_item`; endpoint jenis biaya mengembalikan `maxAmountPerItem` dan `claimedThisYear` | Putuskan sumber plafon (field baru di jenis klaim atau per grade). Aplikasi lalu bisa menampilkan kartu plafon |
| **Pengumuman** | Doctype `Announcement` ada, tetapi tidak ada route ESS | `GET /announcements` dan `POST /announcements/{name}/acknowledge` |
| **Riwayat persetujuan atasan** | `GET /approvals` hanya antrean yang menunggu | `GET /approvals/history` |
| **Rekan tim yang cuti di tanggal sama** | Tidak ada di detail persetujuan | Opsional: `teamConflicts` pada detail persetujuan cuti |
| **Alasan penolakan klaim** | Alasan hanya ada di komentar workflow, bukan field di respons klaim | Sertakan komentar keputusan terakhir di respons klaim |
| **Jenis biaya sesuai aplikasi** | Aplikasi punya 5 jenis tetap yang dicocokkan dengan nama jenis di server | Buat master `ExpenseClaimType` bernama Rawat Jalan, Kacamata, Pelatihan, Perjalanan Dinas, Lainnya, atau ubah aplikasi agar memakai daftar dari server |

## 3. Ada di backend, belum dipakai aplikasi

`GET /payslips/{name}` (dan PDF), `GET /schedules`, `GET/POST /shift-preferences`, `GET/POST /shift-swaps…`, `POST /attendance/punches/{id}/photo`, `GET/POST /face…`, `GET /profile/biodata`, `GET /profile/change-requests`, `POST /files/{doctype}/{field}`, `GET/PUT /feedback/…`. Inbox `/approvals` juga memuat lembur, koreksi absensi, tukar shift, registrasi wajah, perubahan biodata, dan uang muka; aplikasi baru menampilkan cuti dan klaim. Lembur dan koreksi absensi sudah dipakai untuk pengajuan sendiri, tetapi persetujuannya (atasan/HR) belum ada di aplikasi; lampiran koreksi (`POST /files/AttendanceCorrection/attachment`), `dayType` dan `project` lembur juga belum dikirim.

## 4. Ketidaksesuaian kecil

- Data punch: `accuracy` tetap `15.0` dan `isMockLocation` selalu `false` di `SubmitPunchAsync`; isi dari data GPS sungguhan.
- Perubahan telepon/alamat dari profil menjadi *change request* yang perlu persetujuan HR.
- Persetujuan klaim oleh atasan membawa klaim ke verifikasi Finance (bukan langsung disetujui); teks di aplikasi sudah dibuat netral.
