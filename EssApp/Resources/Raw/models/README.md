# Model pengenalan wajah

Aplikasi memuat dua file ONNX dari folder ini (dibundel sebagai `MauiAsset`). Keduanya gratis dan boleh dipakai
untuk produk komersial:

| File | Fungsi | Sumber | Lisensi | Ukuran |
|---|---|---|---|---|
| `face_detection_yunet_2023mar.onnx` | Deteksi wajah + 5 landmark | OpenCV Zoo — YuNet | MIT | ±230 KB |
| `face_recognition_sface_2021dec_int8.onnx` | Embedding wajah 128 dimensi | OpenCV Zoo — SFace | Apache-2.0 | ±9,9 MB |

Unduh dengan skrip (dari root repo):

```powershell
./scripts/download-face-models.ps1
```

atau

```bash
./scripts/download-face-models.sh
```

Catatan penting:

- **Nama dan versi file harus persis seperti di atas.** Kode pra-proses (`Services/Face/FaceEngine.cs`) disesuaikan
  dengan versi ini, dan `FaceEngine.ModelVersion` disimpan di setiap Face Registration. Mengganti model berarti semua
  karyawan harus registrasi ulang.
- **File yang sama** juga harus dipasang di server FrogFrame (folder `models/face` di samping `Apps.Erp.dll`, atau
  path di `Ess:Face:ModelDir`) agar server bisa mencocokkan ulang wajah dari foto absen.
- Jangan memakai model InsightFace (ArcFace, buffalo_*, SCRFD, antelopev2): model pretrained-nya hanya untuk riset
  non-komersial.
- Bila file belum ada, aplikasi tetap jalan: foto absen tetap dikirim tanpa skor wajah dan server yang menilai.
