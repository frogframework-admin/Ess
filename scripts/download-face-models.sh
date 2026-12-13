#!/usr/bin/env bash
# Mengunduh model pengenalan wajah (OpenCV Zoo). YuNet: MIT. SFace: Apache-2.0. Keduanya boleh dipakai komersial.
# Pakai: ./scripts/download-face-models.sh [folder-tujuan]   (default: EssApp/Resources/Raw/models)
set -euo pipefail
target="${1:-$(dirname "$0")/../EssApp/Resources/Raw/models}"
base="https://github.com/opencv/opencv_zoo/raw/main/models"
mkdir -p "$target"
download() {
  local name="$1" url="$2" min="$3"
  echo "Downloading $name..."
  curl -fL --retry 3 -o "$target/$name" "$url"
  local size; size=$(wc -c < "$target/$name")
  # File Git LFS yang belum ter-resolve hanya berupa teks pointer ±130 byte.
  if [ "$size" -lt "$min" ]; then echo "$name is only $size bytes (LFS pointer or error page)" >&2; exit 1; fi
  echo "  $size bytes, sha256 $(sha256sum "$target/$name" | cut -d' ' -f1)"
}
download face_detection_yunet_2023mar.onnx "$base/face_detection_yunet/face_detection_yunet_2023mar.onnx" 100000
download face_recognition_sface_2021dec_int8.onnx "$base/face_recognition_sface/face_recognition_sface_2021dec_int8.onnx" 5000000
echo "Done. Models are in $target"
