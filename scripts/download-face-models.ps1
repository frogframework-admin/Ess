# Mengunduh model pengenalan wajah (OpenCV Zoo) ke EssApp/Resources/Raw/models.
# YuNet: MIT. SFace: Apache-2.0. Keduanya boleh dipakai komersial.
# Pakai: ./scripts/download-face-models.ps1 [-Target <folder>]   (mis. folder models/face di server FrogFrame)
param(
    [string]$Target = (Join-Path $PSScriptRoot "..\EssApp\Resources\Raw\models")
)
$ErrorActionPreference = "Stop"
$base = "https://github.com/opencv/opencv_zoo/raw/main/models"
$files = @(
    @{ Name = "face_detection_yunet_2023mar.onnx";        Url = "$base/face_detection_yunet/face_detection_yunet_2023mar.onnx";          MinBytes = 100KB },
    @{ Name = "face_recognition_sface_2021dec_int8.onnx"; Url = "$base/face_recognition_sface/face_recognition_sface_2021dec_int8.onnx"; MinBytes = 5MB }
)
New-Item -ItemType Directory -Force -Path $Target | Out-Null
foreach ($f in $files) {
    $out = Join-Path $Target $f.Name
    Write-Host "Downloading $($f.Name)..."
    Invoke-WebRequest -Uri $f.Url -OutFile $out
    $size = (Get-Item $out).Length
    # File Git LFS yang belum ter-resolve hanya berupa teks pointer ±130 byte.
    if ($size -lt $f.MinBytes) { throw "$($f.Name) is only $size bytes; the download returned an LFS pointer or an error page." }
    $hash = (Get-FileHash $out -Algorithm SHA256).Hash.ToLowerInvariant()
    Write-Host "  $size bytes, sha256 $hash"
}
Write-Host "Done. Models are in $Target"
