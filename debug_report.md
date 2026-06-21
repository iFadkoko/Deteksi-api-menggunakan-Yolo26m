# 🔍 Laporan Debugging: webcamLaptop.py

## Error Yang Terjadi

```
ValueError: cannot convert float NaN to integer
```

Error ini terjadi di `ultralytics/utils/plotting.py` saat mencoba menggambar bounding box pada frame webcam.

## Kronologi Eksekusi

| Langkah | Status | Detail |
|---------|--------|--------|
| Load model OpenVINO | ✅ Berhasil | Model berhasil dimuat |
| Buka webcam | ✅ Berhasil | Webcam aktif, 640x480 @ 30 FPS |
| Inferensi frame 1-5 | ✅ Berhasil | `(no detections)` — tidak crash |
| Inferensi frame ke-6+ | ❌ **CRASH** | Saat ada deteksi, bounding box mengandung `NaN` |

> [!IMPORTANT]
> Script **tidak langsung crash** — ia berhasil berjalan untuk beberapa frame pertama (yang tidak ada deteksi). Crash hanya terjadi **saat model mendeteksi objek**, karena bounding box yang dihasilkan berisi nilai `NaN` (Not a Number) alih-alih koordinat valid.

## Akar Masalah: Inkompatibilitas Versi OpenVINO ↔ Model End2End

### Fakta yang ditemukan:

| Komponen | Versi | Catatan |
|----------|-------|---------|
| `ultralytics` | **8.4.72** (runtime) | Versi terbaru |
| `openvino` | **2024.6.0** | ⚠️ **Versi LAMA** (Desember 2024) |
| `torch` | **2.12.1+cpu** | CPU-only di venv laptop |
| `numpy` | **2.4.6** | Versi terbaru |
| Model di-export dgn ultralytics | **8.4.66** | Lihat metadata.yaml |
| Model format | **end2end: true** | ⚠️ **Ini kuncinya!** |

### Penjelasan Teknis

1. **Model di-export sebagai `end2end: true`** — Artinya post-processing (NMS/Non-Maximum Suppression) sudah **terintegrasi di dalam graph OpenVINO** itu sendiri, bukan dilakukan oleh Python ultralytics.

2. **OpenVINO 2024.6.0 sudah sangat ketinggalan** dibanding ultralytics 8.4.72. Format output model end2end dari YOLO versi terbaru (YOLOv26m) menggunakan operator/layout tensor yang **tidak sepenuhnya didukung** oleh OpenVINO 2024.6.

3. Akibatnya, inferensi tetap berjalan tapi **output tensor mengandung NaN** untuk sebagian deteksi. Saat ultralytics mencoba menggambar bounding box dari koordinat NaN (`int(NaN)`), Python melempar `ValueError`.

4. Ini juga konsisten dengan file [kernel.errors.txt](file:///c:/Coding/TA/TUGAS%20AKHIR%20FINAL%20FORM/BELAJAR-PYTHON/kernel.errors.txt) yang menunjukkan **kernel-level errors** pada runtime OpenVINO:
   ```
   Error Message: Input V38 = [256, 260) intersects with V37 = [256, 260)
   Error Message: Explicit input 2 must not follow an implicit input 0
   ```
   Ini adalah error internal OpenVINO yang menandakan model graph-nya tidak kompatibel.

## Solusi yang Direkomendasikan

### Opsi 1: **Update OpenVINO** (Direkomendasikan ✅)

Upgrade OpenVINO ke versi terbaru yang kompatibel dengan ultralytics 8.4.x:

```bash
# Aktifkan venv terlebih dahulu
pip install --upgrade openvino openvino-dev
```

Lalu **re-export model** ke OpenVINO format:

```python
from ultralytics import YOLO
model = YOLO("result/finetune/yolov26m_FireAndSmoke/weights/best.pt")
model.export(format="openvino")
```

### Opsi 2: **Gunakan model `.pt` langsung** (Solusi cepat)

Jika tidak ingin berurusan dengan OpenVINO, ubah `webcamLaptop.py` untuk langsung pakai PyTorch model. Ini lebih lambat di CPU tapi pasti berjalan:

```python
from ultralytics import YOLO

model = YOLO("result/finetune/yolov26m_FireAndSmoke/weights/best.pt")
model.predict(source="0", show=True, conf=0.5, stream=True)
```

### Opsi 3: **Re-export dengan `end2end=False`**

Jika ingin tetap pakai OpenVINO lama, export ulang tanpa end2end:

```python
from ultralytics import YOLO
model = YOLO("result/finetune/yolov26m_FireAndSmoke/weights/best.pt")
model.export(format="openvino", end2end=False)
```

> [!WARNING]
> Perhatikan juga bahwa script saat ini **tidak menggunakan `stream=True`**, yang berarti semua hasil inferensi ditumpuk di RAM. Untuk webcam real-time, tambahkan `stream=True` untuk mencegah memory leak.

## Ringkasan

**Error bukan dari kode kamu** — kode `webcamLaptop.py` sudah benar. Masalahnya adalah **OpenVINO 2024.6.0 yang terlalu lama** tidak bisa menjalankan model YOLOv26m end2end yang di-export oleh ultralytics terbaru dengan benar, sehingga menghasilkan output NaN.
