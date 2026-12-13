# Gap Endpoint: ESS Mobile ↔ FrogFramework

Diperbarui 10 Des 2026 setelah endpoint klaim, notifikasi, perangkat push, dan pengirim FCM/APNs ditambahkan ke frogframe (panduan ESS bagian 14–16) dan disambungkan di aplikasi. Berdasarkan pembacaan kode; belum diuji dengan menjalankan server.

## 1. Sudah tersambung

`POST /api/auth/login`, `POST /api/auth/refresh`, `GET /me`, `GET /home`, `GET /leave/types`, `GET|POST /leave/applications`, `POST /leave/applications/{name}/withdraw`, `POST /attendance/punches`, `GET /attendance`, `GET /payslips`, `GET /approvals` (cuti dan klaim), `GET /approvals/{doctype}/{name}`, `POST /approvals/{doctype}/{name}/{decision}`, `POST /profile/change-requests`, `GET /expense-claims/types`, `POST /expense-claims/receipts`, `GET|POST /expense-claims`, `GET /expense-claims/{name}`, `POST /expense-claims/{name}/withdraw`, `GET /notifications`, `GET /notifications/unread-count`, `POST /notifications/{id}/read`, `POST /notifications/read-all`, `POST /devices`, `DELETE /devices/{token}`.

## 2. Dibutuhkan aplikasi, belum ada

| Kebutuhan | Kondisi | Usulan |
|---|---|---|
| **Pengiriman push ke HP** | Pengirim FCM (Android) dan APNs (iOS) sudah ada di backend (`EssPushSender`) dan aktif bila kredensial `Ess:Push:*` diisi | Isi kredensial di server: file service account Firebase, serta key `.p8` + KeyId + TeamId + BundleId Apple (panduan ESS bagian 15). Tanpa itu pengiriman dilewati |
| **Plafon klaim tahunan** | Tidak ada di data. `ExpenseClaimType` hanya punya `max_amount_per_item`; endpoint jenis biaya mengembalikan `maxAmountPerItem` dan `claimedThisYear` | Putuskan sumber plafon (field baru di jenis klaim atau per grade). Aplikasi lalu bisa menampilkan kartu plafon |
| **Rekan tim yang cuti di tanggal sama** | Tidak ada di detail persetujuan | Opsional: `teamConflicts` pada detail persetujuan cuti |
| **Alasan penolakan klaim** | Alasan hanya ada di komentar workflow, bukan field di respons klaim | Sertakan komentar keputusan terakhir di respons klaim |
| **Jenis biaya sesuai aplikasi** | Aplikasi punya 5 jenis tetap yang dicocokkan dengan nama jenis di server | Buat master `ExpenseClaimType` bernama Rawat Jalan, Kacamata, Pelatihan, Perjalanan Dinas, Lainnya, atau ubah aplikasi agar memakai daftar dari server |

## 3. Ada di backend, belum dipakai aplikasi

Yang belum dipakai aplikasi: liveness wajah (skor `liveness` masih dikirim kosong), perubahan biodata untuk kolom berbentuk tabel (kontak darurat, tanggungan, rekening bank, dokumen identitas; aplikasi baru mendukung kolom tunggal), dan uang muka (belum ada endpoint ESS). Sudah dipakai: registrasi dan pencocokan wajah (`GET /face`, `GET /face/template`, `POST /face/registrations`, field `face` pada punch; YuNet + SFace via ONNX Runtime, lihat `EssApp/Resources/Raw/models/README.md`), slip gaji (rincian dan PDF), foto absen, jadwal dan preferensi shift, perubahan biodata (kolom tunggal), feedback 360, lembur, koreksi absensi, tukar shift, pengumuman, dan riwayat persetujuan. Yang masih kurang: `project` pada lembur (tidak ada pencarian proyek) dan pencarian rekan untuk tukar shift (kode karyawan diketik manual).

## 4. Ketidaksesuaian kecil

- Data punch: `accuracy` tetap `15.0` dan `isMockLocation` selalu `false` di `SubmitPunchAsync`; isi dari data GPS sungguhan.
- Perubahan telepon/alamat dari profil menjadi *change request* yang perlu persetujuan HR.
- Persetujuan klaim oleh atasan membawa klaim ke verifikasi Finance (bukan langsung disetujui); teks di aplikasi sudah dibuat netral.

## 5. Ditambahkan di backend pada pembaruan ini

- `GET /announcements`, `POST /announcements/{name}/acknowledge`.
- `GET /approvals/history` (riwayat berdasarkan peran, bukan audit per orang).
- Perbaikan: `POST /shift-swaps` dengan `submit: true` memakai aksi workflow **Submit for peer acceptance** (sebelumnya `Request Swap`, yang tidak ada di workflow).

- `GET /schedules` kini mengembalikan `scheduledStart`/`scheduledEnd` dalam zona waktu aplikasi (sebelumnya UTC mentah, tidak konsisten dengan DTO ESS lain).
- Server belum memaksa foto absen walau `ess_require_photo` menyala: tidak ada alasan `photo_missing`. Pemaksaan sementara di aplikasi.
