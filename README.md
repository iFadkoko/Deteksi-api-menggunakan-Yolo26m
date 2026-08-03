# 🔥 Fire & Smoke Detection — YOLOv26m

Sistem deteksi kebakaran dan asap secara real-time menggunakan model **YOLOv26m** (Ultralytics).  
Project ini dirancang untuk dua skenario utama:

| Skenario | Target Hardware | Tujuan & Karakteristik |
|----------|-----------------|------------------------|
| **Fine-Tuning** | Workstation / PC GPU (NVIDIA) | Pelatihan & fine-tuning model pada dataset custom |
| **Inference** | Perangkat Low-Power / Laptop (CPU/iGPU) | Deteksi real-time hemat daya & ringan via OpenVINO |

---

## 📋 Persyaratan Sistem

### Python
| Komponen | Versi |
|----------|-------|
| **Python** | `3.10` – `3.12` _(rekomendasi: **3.11**)_ |

> [!WARNING]
> **Hindari Python 3.13+** — beberapa dependensi seperti `torch`, `openvino`, dan `ultralytics` belum sepenuhnya stabil atau belum tersedia wheel resmi untuk Python 3.13. Gunakan Python 3.11 untuk kompatibilitas terbaik.

### Skenario Fine-Tuning (GPU Training)
| Komponen | Minimum | Rekomendasi |
|----------|---------|-------------|
| GPU | NVIDIA GTX 1060 (6GB VRAM) | NVIDIA RTX 3060+ (8GB+ VRAM) |
| RAM | 8 GB | 16 GB+ |
| CUDA | 12.1 | 12.4 |
| cuDNN | 8.x | 9.x |
| OS | Windows 10 / Ubuntu 20.04 | Windows 11 / Ubuntu 22.04 |

### Skenario Inference (Low-Power / Laptop)
Direkomendasikan untuk perangkat dengan konsumsi daya rendah (low-power) seperti laptop, mini PC, atau edge device yang memanfaatkan akselerasi CPU dan iGPU (Intel Iris Xe / UHD Graphics).

| Komponen | Minimum | Rekomendasi |
|----------|---------|-------------|
| CPU | Intel Core i5 Gen 10+ / Equivalent | Intel Core i5-1135G7+ (Tiger Lake) |
| RAM | 8 GB | 16 GB |
| iGPU | Intel UHD Graphics | Intel Iris Xe Graphics |
| OS | Windows 10 / Ubuntu 20.04 | Windows 11 |

---

## 📁 Struktur Direktori

```text
fire-smoke-detection/
│
├── .gitignore
├── README.md
├── dataset.yaml                ← Konfigurasi path dataset dan daftar kelas
│
├── Models/                     ← Semua file model weights
│   ├── yolo26m.pt              ← Pre-trained base model (Ultralytics)
│   └── best.pt                 ← Model terbaik hasil fine-tuning (auto-copy setelah training)
│
├── Dataset/                    ← Dataset dalam format YOLO (images + labels)
│   ├── train/
│   │   ├── images/
│   │   └── labels/
│   ├── valid/
│   │   ├── images/
│   │   └── labels/
│   └── test/
│       ├── images/
│       └── labels/
│
├── FineTuning/                 ← Script training & evaluasi model
│   ├── RunTraining.py          ← Fine-tuning YOLOv26m pada dataset custom
│   └── val.py                  ← Evaluasi metrik akurasi (mAP50, mAP75, mAP50-95)
│
├── Inference/                  ← Script deteksi real-time
│   └── webcamLaptop.py         ← Deteksi via webcam + auto OpenVINO + fallback PyTorch
│
├── Utils/                      ← Utility scripts
│   ├── export.py               ← Konversi model .pt → OpenVINO IR format
│   └── checkCUDA.py            ← Cek ketersediaan GPU NVIDIA (CUDA)
│
├── Requirements/               ← Daftar dependensi pip
│   ├── requirementFineTuning.txt  ← Dependensi untuk Fine-Tuning (PyTorch + CUDA 12.4)
│   └── requirementInference.txt   ← Dependensi untuk Inferensi Low-Power (OpenVINO)
│
├── Screenshots/                ← Folder untuk menyimpan hasil screenshot deteksi
│
└── Result/                     ← Output otomatis dari Ultralytics saat training
    └── finetune/
        └── yolov26m_FireAndSmoke/
            └── weights/
                ├── best.pt
                └── last.pt
```

---

## ⚙️ Instalasi

### 1. Clone Repository

```bash
git clone https://github.com/<username>/fire-smoke-detection.git
cd fire-smoke-detection
```

### 2. Buat Virtual Environment

```bash
python -m venv venv
```

Aktivasi:
```bash
# Windows
venv\Scripts\activate

# Linux / macOS
source venv/bin/activate
```

### 3. Install Dependensi

Pilih salah satu sesuai kebutuhan skenario Anda:

**A. Untuk Fine-Tuning (GPU Training):**
```bash
pip install -r Requirements/requirementFineTuning.txt
```

**B. Untuk Inference (Perangkat Low-Power / Laptop):**
> Khusus dirancang agar deteksi berjalan lancar dan hemat daya di laptop/device tanpa butuh GPU berat, memanfaatkan toolkit **OpenVINO**.
```bash
pip install -r Requirements/requirementInference.txt
```

> [!TIP]
> Untuk skenario Fine-Tuning, pastikan CUDA Toolkit sudah terinstall di PC Anda sebelum menjalankan `pip install`. Cek versi CUDA dengan `nvcc --version` atau `nvidia-smi`.

---

## 🧠 Tentang Model & Dataset

### Base Model
- **Arsitektur:** YOLOv26m (medium) — keseimbangan antara akurasi dan kecepatan
- **Pre-trained weights:** `Models/yolo26m.pt` dari Ultralytics

### Kelas Deteksi
Model mendeteksi **4 kelas** objek yang dikonfigurasi di `dataset.yaml`:

| ID | Kelas | Deskripsi |
|----|-------|-----------|
| 0 | `fire` | Api / nyala api yang terlihat |
| 1 | `light` | Cahaya terang (untuk membedakan dari api) |
| 2 | `nonfire` | Objek bukan api (negatif / background) |
| 3 | `smoke` | Asap |

### Hyperparameter Training
Konfigurasi training default di `FineTuning/RunTraining.py`:

| Parameter | Nilai | Keterangan |
|-----------|-------|------------|
| `epochs` | 35 | Jumlah epoch pelatihan |
| `batch` | -1 | Auto-batch (menyesuaikan VRAM GPU) |
| `imgsz` | 640 | Resolusi input gambar (640×640 piksel) |
| `device` | 0 | GPU pertama (index 0) |
| `task` | detect | Mode object detection |

---

## 🚀 Cara Menjalankan

> [!NOTE]
> Semua script menggunakan **Dynamic Path Resolution** (`pathlib`), sehingga bisa dijalankan dari folder root project tanpa harus `cd` ke subfolder.

### 1. Cek GPU CUDA _(Fine-Tuning)_

Pastikan PyTorch mengenali GPU sebelum memulai pelatihan:

```bash
python Utils/checkCUDA.py
```

Output yang diharapkan:
```
APAKAH CUDA TERSEDIA? True
JUMLAH GPU: 1
```

### 2. Memulai Fine-Tuning Model

Melatih YOLOv26m pada dataset fire & smoke:

```bash
python FineTuning/RunTraining.py
```

**Apa yang terjadi:**
1. Model `yolo26m.pt` di-load dari `Models/`
2. Training berjalan selama 35 epoch menggunakan GPU
3. Hasil training disimpan ke `Result/finetune/yolov26m_FireAndSmoke/`
4. Model terbaik (`best.pt`) otomatis disalin ke `Models/best.pt`

### 3. Evaluasi / Validasi Model

Mengukur performa model terhadap data validasi:

```bash
python FineTuning/val.py
```

**Output berupa metrik akurasi:**
- **mAP50-95** — Mean Average Precision pada IoU 0.50 sampai 0.95
- **mAP50** — Mean Average Precision pada IoU 0.50 (toleransi tinggi)
- **mAP75** — Mean Average Precision pada IoU 0.75 (lebih ketat)

### 4. Ekspor ke OpenVINO _(Opsional)_

Konversi model PyTorch ke format OpenVINO IR agar inference di perangkat low-power / CPU Intel lebih cepat:

```bash
python Utils/export.py
```

> [!TIP]
> Langkah ini opsional — script `Inference/webcamLaptop.py` sudah bisa auto-export OpenVINO saat pertama kali dijalankan. Gunakan script ini jika ingin mengekspor secara manual.

### 5. Menjalankan Deteksi Real-Time _(Laptop / Low-Power Device)_

```bash
python Inference/webcamLaptop.py
```

**Fitur utama:**
- Auto-detect backend (OpenVINO → PyTorch fallback)
- Auto-export model ke OpenVINO jika belum ada
- Deteksi NaN otomatis dan fallback ke PyTorch
- Threaded webcam capture untuk latensi rendah
- Overlay FPS dan inference time
- Optimasi CPU threads untuk prosesor hemat daya (misal Intel i5-1135G7)

**Kontrol keyboard:**

| Tombol | Fungsi |
|--------|--------|
| `Q` | Keluar dari aplikasi |
| `S` | Simpan screenshot ke folder `Screenshots/` |

**Argumen opsional:**
```bash
python Inference/webcamLaptop.py --conf 0.5 --imgsz 480 --backend pytorch --camera 1
```

| Argumen | Default | Deskripsi |
|---------|---------|-----------|
| `--conf` | 0.35 | Confidence threshold |
| `--imgsz` | 640 | Resolusi inference (320/480/640) |
| `--camera` | 0 | ID kamera webcam |
| `--backend` | auto | Backend: `auto`, `openvino`, `pytorch` |
| `--device` | cpu | Device: `cpu` atau `gpu` (Intel Iris Xe) |
| `--no-thread` | — | Nonaktifkan threaded capture |
| `--no-fps` | — | Sembunyikan overlay FPS |

---

## 🔄 Alur Kerja (Workflow)

```
┌─────────────────────────────────────────────────────────────┐
│                    SKENARIO FINE-TUNING                     │
│                        (GPU Workstation)                    │
│                                                             │
│  1. checkCUDA.py     → Pastikan GPU terdeteksi              │
│  2. RunTraining.py   → Fine-tune model (35 epoch)           │
│  3. val.py           → Evaluasi akurasi model               │
│  4. export.py        → (Opsional) Konversi ke OpenVINO      │
│                                                             │
│  Output: Models/best.pt                                     │
└──────────────────────────┬──────────────────────────────────┘
                           │ Transfer best.pt
                           ▼
┌─────────────────────────────────────────────────────────────┐
│                    SKENARIO INFERENCE                       │
│               (Laptop / Low-Power Device)                   │
│                                                             │
│  5. webcamLaptop.py  → Deteksi real-time hemat daya         │
│     - Auto-load best.pt dari Models/                        │
│     - Auto-export ke OpenVINO (jika belum ada)              │
│     - Fallback ke PyTorch jika OpenVINO gagal               │
│                                                             │
└─────────────────────────────────────────────────────────────┘
```

---

## 📝 Catatan Penting

- **Dataset tidak disertakan** dalam repository ini (sudah di-`.gitignore`). Siapkan dataset dalam format YOLO dan letakkan di folder `Dataset/` sesuai struktur di atas.
- **Virtual environment (`venv/`)** juga tidak disertakan. Buat ulang dengan langkah instalasi di atas.
- Folder `Result/` akan ter-generate otomatis oleh Ultralytics saat training pertama kali dijalankan.
- Jika training dijalankan lebih dari sekali, Ultralytics akan menambahkan suffix angka pada nama run (contoh: `yolov26m_FireAndSmoke2`, `yolov26m_FireAndSmoke3`, dst). Model terbaik dari run terakhir akan otomatis menimpa `Models/best.pt`.
