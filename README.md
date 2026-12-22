# 🔥 FireGuard AI v2.0.0 — Deteksi Api & Asap Real-Time (YOLOv26m)

[![Release v2.0.0](https://img.shields.io/badge/Release-v2.0.0-76B900?style=flat-square&logo=github)](https://github.com/iFadkoko/Deteksi-api-menggunakan-Yolo26m/releases/tag/v2.0.0)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11%20(x64)-0071C5?style=flat-square&logo=windows)](https://github.com/iFadkoko/Deteksi-api-menggunakan-Yolo26m/releases/tag/v2.0.0)
[![Stack](https://img.shields.io/badge/Stack-.NET%208%20WPF%20%7C%20C%23-512BD4?style=flat-square&logo=dotnet)](App/FireGuardAI.sln)
[![Inference](https://img.shields.io/badge/Inference-DirectML%20%7C%20TensorRT%20%7C%20OpenVINO%20%7C%20CPU-ED1C24?style=flat-square)](Docs/ARCHITECTURE.md)
[![Design](https://img.shields.io/badge/UI%20Design-FigCraft%20v2%20(0px%20Obsidian)-111113?style=flat-square)](Design/v2/DESIGN_SYSTEM_V2.md)

Sistem deteksi kebakaran dan asap real-time berbasis **YOLOv26m** (Ultralytics), dikemas sebagai aplikasi desktop Windows ringan (**C# .NET 8 WPF**) dengan arsitektur **multi-backend akselerasi hardware** (`ONNX DirectML`, `OpenVINO™ IR`, `NVIDIA TensorRT`, dan `ONNX CPU`), tema dinamis adaptif (**NVIDIA Green / AMD Red / Intel Blue**), serta **desain ulang v2 bergaya industrial presisi** (*0px sharp corners, clean camera viewport, external 3-zone FPS line chart*).

> **📥 Unduh Rilis v2.0.0 (Windows x64 — Siap Pakai Tanpa Install Python/.NET):**
> - **[🪟 Windows Installer (`FireGuardAI-Setup-2.0.0-win-x64.exe`)](https://github.com/iFadkoko/Deteksi-api-menggunakan-Yolo26m/releases/download/v2.0.0/FireGuardAI-Setup-2.0.0-win-x64.exe)** — Instalasi lengkap dengan shortcut Desktop/Start Menu & Uninstaller.
> - **[📦 Portable Edition (`FireGuardAI-Portable-2.0.0-win-x64.zip`)](https://github.com/iFadkoko/Deteksi-api-menggunakan-Yolo26m/releases/download/v2.0.0/FireGuardAI-Portable-2.0.0-win-x64.zip)** — Ekstrak dan langsung jalankan `FireGuardAI.exe` tanpa instalasi.
> - **[🏷️ Halaman Rilis v2.0.0 & Checksum SHA-256](https://github.com/iFadkoko/Deteksi-api-menggunakan-Yolo26m/releases/tag/v2.0.0)**

![FireGuard AI v2 Live Monitor — NVIDIA Green](Docs/screenshots/v2/02_live_monitor_nvidia_fire.png)

---

## ✨ Fitur Utama FireGuard AI v2.0.0

- **One-Time First-Run Hardware & Discharge Wizard** — Muncul **satu kali saja** saat aplikasi pertama kali dijalankan (`firstRunComplete: true` tersimpan di `%AppData%\FireGuardAI\config.json`). Mendeteksi CPU, GPU, status *Dedicated GPU*, dan merekomendasikan backend optimal sesuai profil daya (*AC Performance / Balanced / Battery Eco*).
- **Clean Camera Viewport (Zero HUD Clutter)** — Preview kamera sepenuhnya bersih dari overlay FPS, badge `ACTIVE`/`IDLE`, maupun label resolusi. Di dalam frame video hanya tampil *bounding box* tajam `0px` (`FIRE` / `SMOKE`).
- **External 3-Zone Real-Time FPS Line Chart** — Grafik FPS berjalan di luar preview kamera dengan pewarnaan ambang batas otomatis:
  - 🔴 **Merah (`< 5 FPS`)** — Kritis / bottleneck
  - 🟡 **Kuning (`5–30 FPS`)** — Sedang / waspada
  - 🟢 **Hijau (`≥ 30 FPS`)** — Optimal / real-time lancar
- **Hardware Camera Capability Probe (4K UHD → 320×240)** — Enumerasi pin **DirectShow COM (`IAMStreamConfig`)** non-blocking untuk 10 standar resolusi (`3840×2160` hingga `320×240`). Mode yang tidak didukung sensor webcam otomatis dikunci dan dinonaktifkan (`UNSUPPORTED BY DEVICE`).
- **Multi-Backend Hardware Acceleration** — Mendukung `ONNX Runtime (DirectML)`, `NVIDIA TensorRT 11.0 / CUDA`, `OpenVINO™ IR` (dengan *NaN guard*), dan `ONNX CPU Multi-Thread`.
- **Tema Dinamis Adaptif Platform** — Berubah otomatis (atau manual lewat switcher `[AUTO | NV | AMD | INT]`) mengikuti GPU yang digunakan: **NVIDIA Hijau (`#76B900`)**, **AMD Merah (`#ED1C24`)**, dan **Intel Biru (`#0071C5`)**.
- **Kontrol Sumber & Audit Lengkap** — Mendukung **Webcam (DirectShow)**, **File Video**, **Gambar**, dan **RTSP CCTV**, slider Confidence/IoU, ukuran tensor (`320` / `480` / `640`), filter 4 kelas (`fire`, `light`, `nonfire`, `smoke`), *auto-snapshot*, alarm suara terpisah (*Audible Hazard Chime*), serta ekspor log ke **CSV**.

---

## 📸 Penjelasan Fitur & Tangkapan Layar

### 1. One-Time First-Run Hardware & Discharge Setup Wizard
Muncul **hanya pada peluncuran pertama** untuk melakukan kalibrasi cepat spesifikasi perangkat:
- **01 // Detected Host Hardware:** Mendeteksi CPU, GPU, VRAM, driver, dan ketersediaan runtime (`DirectML`, `CUDA/TRT`, `OpenVINO`) secara otomatis.
- **02 // Dedicated GPU Confirmation:** Pengguna dapat memilih `YES — DEDICATED GPU PRESENT` atau `NO — INTEGRATED GPU / CPU ONLY`.
- **03 // Power & Battery Discharge Profile:** Memilih kebijakan termal & batas FPS (`AC / Max Performance` unlimited, `Balanced / Hybrid` 30 FPS cap, atau `Battery / Low Discharge` 15 FPS cap).
- **04 // Auto-Configured Engine Summary:** Menampilkan ringkasan backend dan menyimpan hasil ke `%AppData%\FireGuardAI\config.json` (tetap dapat diubah kapan saja melalui menu **Settings** atau tombol `RE-RUN FIRST-RUN WIZARD`).

![One-Time First-Run Hardware & Discharge Wizard](Docs/screenshots/v2/01_live_wizard.png)

---

### 2. Live Monitor — Clean Camera Viewport & External 3-Zone FPS Line Chart
Halaman pemantauan utama dengan **Left Sidebar (`220px`)** dan ikon vektor geometris yang tegas:
- **Viewport Bersih (Tanpa Overlay):** Hanya menampilkan umpan kamera dan *bounding box* tajam `0px` (`FIRE` merah / `SMOKE` ungu) sehingga visual objek kebakaran tidak tertutup HUD.
- **Status Bar Deteksi Api Terpisah:** Berada di bawah viewport (`FIRE DETECTED · X FIRE · Y SMOKE · MAX ZZ%` atau `NO FIRE — SCENE CLEAR`) berdampingan dengan pemilih sumber (`WEBCAM`, `VIDEO`, `IMAGE`, `RTSP`).
- **Grafik FPS 3-Zona Eksternal:** Menampilkan throughput real-time 60 detik lengkap dengan statistik `MIN`, `AVG`, `MAX`, `LAT`, dan *gutter* label kanan yang bersih.
- **Panel Parameter Kanan:** Jumlah deteksi, latensi inferensi, slider Confidence & NMS IoU, ukuran input tensor (`320×320`, `480×480`, `640×640`), filter 4 kelas dengan hitungan live, serta daftar event terbaru + tombol `EXPORT CSV`.

![Live Monitor — NVIDIA Green](Docs/screenshots/v2/02_live_monitor_nvidia_fire.png)

---

### 3. Cameras & Resolution Capability Matrix (4K UHD → 320×240)
Menguji kemampuan perangkat webcam secara langsung menggunakan **Windows DirectShow COM (`IAMStreamConfig`)** tanpa memblokir stream atau menyebabkan *hang*:
- Mendukung **10 standar resolusi penuh** dari **4K UHD (`3840×2160`)**, `QHD (2560×1440)`, `FHD (1920×1080)`, `HD+ (1600×900)`, `HD (1280×720)`, `qHD (960×540)`, `SVGA (800×600)`, `VGA (640×480)`, `nHD (480×360)`, hingga **QVGA (`320×240`)**.
- Resolusi yang **tidak didukung oleh sensor webcam** otomatis berwarna redup, bertanda ikon gembok, dan tombolnya dinonaktifkan (`UNSUPPORTED BY DEVICE`).
- Saat pengguna menekan `RE-PROBE HARDWARE` ketika webcam sedang aktif, stream dilepas sementara secara aman dan dilanjutkan kembali setelah *probe* selesai.

![Cameras & Resolution Capability Matrix](Docs/screenshots/v2/03_live_cameras_matrix.png)

---

### 4. Active Settings & Hardware Configuration
Seluruh konfigurasi hasil kalibrasi awal tetap aktif dan dapat disesuaikan kapan saja:
- **Active Hardware & Dedicated GPU Toggle:** Mengalihkan mode GPU diskrit (`YES`) vs iGPU/CPU (`NO`) — saat disetel ke `NO`, backend DirectML dan TensorRT otomatis diblokir agar beralih ke OpenVINO/CPU.
- **Inference Execution Backend:** Pilih langsung antara `DirectML`, `TensorRT / CUDA`, `OpenVINO IR`, atau `ONNX CPU`.
- **Power Profile, FPS Ceiling & Threads:** Mengatur profil daya, batas frame rate (`UNLIMITED / 60 / 30 / 15 FPS`), jumlah worker thread CPU, serta *auto-probe* webcam saat startup.
- **Model File Paths & Accent Theme:** Edit/browse file model `.onnx`, `.xml` (OpenVINO), dan `.engine` (TensorRT), atur folder snapshot, aktifkan *Auto-Snapshot* dan *Audible Hazard Chime* (independen satu sama lain), serta tombol `RE-RUN FIRST-RUN WIZARD` dan `RESET DEFAULTS`.

![Active Settings & Hardware Configuration](Docs/screenshots/v2/04_live_settings_active.png)

---

### 5. Tema Dinamis Multi-Platform (AMD Red & Intel Blue)
Selain aksen **NVIDIA Green (`#76B900`)**, UI otomatis menyesuaikan warna aksen dengan perangkat keras pengguna atau dapat dipilih secara manual lewat `[AUTO | NV | AMD | INT]` di bagian bawah sidebar:

| AMD Red (`#ED1C24`) — Radeon / Ryzen | Intel Blue (`#0071C5`) — OpenVINO / Iris Xe / Arc |
|---|---|
| ![Live Monitor — AMD Red](Docs/screenshots/v2/05_live_monitor_amd_red.png) | ![Live Monitor — Intel Blue](Docs/screenshots/v2/06_live_monitor_intel_blue.png) |

---

### 6. Telemetry Event Logs & Hardware Engine Matrix
Dua workspace khusus untuk audit riwayat deteksi dan inspeksi akselerator AI secara menyeluruh:

| Telemetry — Riwayat Deteksi, FPS & Ekspor CSV | Hardware — Matriks CPU/GPU, Daya & Backend |
|---|---|
| ![Telemetry Event Logs](Docs/screenshots/v2/07_live_telemetry.png) | ![Hardware Engine Matrix](Docs/screenshots/v2/08_live_hardware.png) |

---

### 7. Sistem Desain Anti-Slop v2 (FigCraft)
Seluruh antarmuka dibangun di **FigCraft** sebelum masuk ke tahap implementasi C# WPF dengan disiplin desain industrial:
- **Strict `0px` Corner Radius** — Tanpa kartu *rounded* atau *pill badge* dekoratif; pemisahan panel murni memakai garis *hairline* `1px` (`#242428`).
- **Palet Neutral Obsidian** — Bebas *blue tint* dan *neon glow* (`#050506` → `#1E1E22`).
- **Tipografi Presisi** — `Segoe UI` untuk navigasi/label + `Cascadia Mono` (*tabular numerals*) untuk angka telemetri agar tidak bergeser saat berubah real-time.
- **14 Ikon Vektor Geometris** — *Stroke* `2px`, *square-cap / miter-join* untuk keterbacaan tajam di layar monitor beresolusi tinggi maupun rendah.

| Spesifikasi Design System v2 (`0px`, Palet, Tipe, Ikon) | Overview 5 Layar di FigCraft v2 |
|---|---|
| ![Design System Spec v2](Design/v2/exports/05_Design_System_Spec.png) | ![FigCraft v2 Overview](Design/v2/exports/FigCraft_v2_Overview.png) |

---

## 📊 Benchmark Inferensi Nyata (Portable v2)

Hasil pengujian langsung aplikasi **FireGuard AI v2 Portable** (`Release/Portable/FireGuardAI/FireGuardAI.exe`) pada `sample_fire_industrial.jpg` (`640×640`, `conf=0.25`, 10 iterasi per backend):

| Backend | Perangkat Uji | Latensi Inferensi | Pure FPS | Full Pipeline FPS | Deteksi |
|---|---|---:|---:|---:|---|
| **ONNX DirectML (GPU)** | NVIDIA GeForce RTX 2060 SUPER (8 GB) | **15.07 ms** | **66.3 FPS** | **60.4 FPS** (`16.55 ms`) | `smoke 28.1%`, `fire 26.4%` |
| **OpenVINO™ (`AUTO`)** | Host CPU / iGPU | 382.23 ms | 2.6 FPS | 2.6 FPS (`384.13 ms`) | `smoke 28.1%`, `fire 26.4%` |
| **ONNX CPU Multi-Thread** | AMD Ryzen 3 3300X (4C/8T) | 427.43 ms | 2.3 FPS | 2.3 FPS (`430.61 ms`) | `smoke 28.1%`, `fire 26.4%` |

> **Verifikasi Hardware Probe Webcam Fisik:** Diuji langsung pada webcam USB `DV20 USB CAMERA` (DirectShow) — selesai dalam **4.84 detik** (`EXIT=0`), mendeteksi **4 mode didukung** (`1920×1080`, `1280×720`, `640×480`, `320×240` — semua `MJPG @ 30 FPS`) dan otomatis mengunci **6 mode tidak didukung** (`4K UHD`, `QHD`, `HD+`, `qHD`, `SVGA`, `nHD`).

---

## 🚀 Cara Instalasi & Menjalankan Aplikasi Desktop

### Opsi 1 — Windows Installer (Direkomendasikan untuk End User)
1. Unduh **`FireGuardAI-Setup-2.0.0-win-x64.exe`** dari [GitHub Releases v2.0.0](https://github.com/iFadkoko/Deteksi-api-menggunakan-Yolo26m/releases/tag/v2.0.0).
2. Jalankan installer dan ikuti panduan instalasi (*wizard*).
3. Buka **FireGuard AI** dari Start Menu atau shortcut Desktop.
4. Selesaikan **First-Run Hardware & Discharge Wizard** (hanya muncul sekali saja), lalu siap digunakan!

### Opsi 2 — Portable Edition (Tanpa Instalasi)
1. Unduh **`FireGuardAI-Portable-2.0.0-win-x64.zip`** dari [GitHub Releases v2.0.0](https://github.com/iFadkoko/Deteksi-api-menggunakan-Yolo26m/releases/tag/v2.0.0).
2. Ekstrak seluruh isi arsip `.zip` ke folder pilihan Anda.
3. Jalankan `FireGuardAI\FireGuardAI.exe` — tidak memerlukan instalasi Python maupun .NET Runtime.

### Opsi 3 — Build dari Source Code (Developer)
Prasyarat: **.NET 8 SDK** (`win-x64`) dan (opsional) **Inno Setup 6** untuk membuat installer `.exe`.
```powershell
git clone https://github.com/iFadkoko/Deteksi-api-menggunakan-Yolo26m.git
cd Deteksi-api-menggunakan-Yolo26m

# Build aplikasi WPF
dotnet build App/FireGuardAI/FireGuardAI.csproj -c Release

# Publish self-contained Portable
dotnet publish App/FireGuardAI/FireGuardAI.csproj -c Release -r win-x64 --self-contained true -o Release/Portable/FireGuardAI

# Salin model ONNX / OpenVINO hasil ekspor ke Release/Portable/FireGuardAI/Models/
# (Opsional) Build Installer Windows menggunakan Inno Setup 6:
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" Installer/FireGuardAI.iss
```

### Argumen CLI Aplikasi (Opsional / Diagnostik)
| Argumen | Keterangan |
|---|---|
| `--view <wizard\|monitor\|cameras\|telemetry\|hardware\|settings>` | Membuka langsung halaman tertentu |
| `--show-wizard` / `--skip-wizard` | Memaksa tampilkan atau lewati First-Run Wizard |
| `--backend <auto\|directml\|openvino\|tensorrt\|cpu>` | Memilih backend inferensi saat startup |
| `--theme <auto\|nvidia\|amd\|intel>` | Mengatur tema aksen hardware |
| `--model <path>` | Menentukan file model kustom (`.onnx`, `.xml`, atau `.engine`) |
| `--conf <float>` | Mengatur ambang confidence awal (default `0.25`) |
| `--demo-image <path>` | Menjalankan inferensi pada gambar sampel |
| `--benchmark <N> --bench-out <file>` | Mengukur rata-rata latensi & FPS inferensi |
| `--config <path>` | Menggunakan file konfigurasi JSON terisolasi |

---

## 📚 Dokumentasi Lengkap

| Dokumen | Deskripsi |
|---|---|
| [Docs/ARCHITECTURE.md](Docs/ARCHITECTURE.md) | Arsitektur teknis aplikasi C# WPF, diagram alur inferensi, fallback backend, & pipeline rilis |
| [Docs/Buku_Panduan_FireGuard_AI.pdf](Docs/Buku_Panduan_FireGuard_AI.pdf) | Buku panduan pengguna berbahasa Indonesia (format PDF) |
| [Design/v2/DESIGN_SYSTEM_V2.md](Design/v2/DESIGN_SYSTEM_V2.md) | Spesifikasi lengkap Design System v2 (palet obsidian, tipografi, grid, ikon, anti-slop rules) |
| [Design/v2/FireGuard_UI_v2.figcraft](Design/v2/FireGuard_UI_v2.figcraft) | File desain native FigCraft v2 (5 layar 1440×900) |

---

## 📁 Struktur Direktori

```text
Deteksi-api-menggunakan-Yolo26m/
│
├── App/
│   ├── FireGuardAI.sln             ← Solution Visual Studio (.NET 8 WPF)
│   └── FireGuardAI/
│       ├── Core/
│       │   ├── Hardware/           ← HardwareDetector (CPU/GPU/VRAM/Power)
│       │   ├── Inference/          ← Multi-backend (DirectML, OpenVINO, TensorRT, CPU)
│       │   ├── Media/              ← CameraCapabilityProber (DirectShow COM), FrameSourceManager, OverlayRenderer
│       │   └── Models/             ← AppSettings (config.json), HardwareProfile, InferenceMetrics
│       ├── Controls/               ← FpsLineChart (3-zone real-time FPS chart)
│       ├── Themes/                 ← DarkBase.xaml (0px), Icons.xaml (14 vektor), Accent Nvidia/AMD/Intel
│       ├── ViewModels/             ← MainViewModel (MVVM)
│       └── Views/                  ← FirstRunWizard, LiveMonitor, CamerasMatrix, Telemetry, Hardware, Settings
│
├── Design/
│   ├── v2/                         ← Desain FigCraft v2, DESIGN_SYSTEM_V2.md, & exports PNG
│   └── exports/                    ← Arsip desain v1
│
├── Docs/
│   ├── ARCHITECTURE.md             ← Dokumentasi arsitektur teknis
│   ├── Buku_Panduan_FireGuard_AI.pdf
│   └── screenshots/v2/             ← Screenshot live aplikasi v2 untuk dokumentasi
│
├── Installer/
│   └── FireGuardAI.iss             ← Script Inno Setup 6 (membuat Setup v2.0.0 .exe)
│
├── Assets/SampleMedia/             ← Gambar sampel untuk uji & demo deteksi
├── Models/                         ← File model weights (bobot besar di-gitignore / tersedia di Release)
├── FineTuning/                     ← Script training & validasi model YOLOv26m
├── Inference/                      ← Script inferensi Python (laptop / low-power OpenVINO)
├── Utils/                          ← export_all.py (ONNX/OpenVINO/TensorRT), export.py, checkCUDA.py
├── Requirements/                   ← Daftar dependensi Python (Fine-Tuning & Inference)
└── dataset.yaml                    ← Konfigurasi path dataset & 4 kelas deteksi
```

---

## 🧪 Pipeline Pelatihan & Script Python (Original)

Project ini tetap menyediakan seluruh pipeline pelatihan dan inferensi Python asli:

| Skenario | Target Hardware | Tujuan & Karakteristik |
|---|---|---|
| **Fine-Tuning** | Workstation / PC GPU (NVIDIA) | Pelatihan & fine-tuning model YOLOv26m pada dataset kustom |
| **Inference** | Perangkat Low-Power / Laptop (CPU/iGPU) | Deteksi real-time hemat daya & ringan via OpenVINO |

### Persyaratan Python
| Komponen | Versi |
|---|---|
| **Python** | `3.10` – `3.13` *(rekomendasi: **3.11**)* |

> [!WARNING]
> **Hindari Python 3.14+** — beberapa dependensi seperti `torch`, `openvino`, dan `ultralytics` membutuhkan versi Python yang stabil. Gunakan **Python 3.11** untuk kompatibilitas terbaik.

### Skenario Fine-Tuning (GPU Training)
| Komponen | Minimum | Rekomendasi |
|---|---|---|
| GPU | NVIDIA GTX 1060 (6GB VRAM) | NVIDIA RTX 3060+ (8GB+ VRAM) |
| RAM | 8 GB | 16 GB+ |
| CUDA | 12.1 | 12.4 |
| cuDNN | 8.x | 9.x |
| OS | Windows 10 / Ubuntu 20.04 | Windows 11 / Ubuntu 22.04 |

### Skenario Inference (Low-Power / Laptop)
| Komponen | Minimum | Rekomendasi |
|---|---|---|
| CPU | Intel Core i5 Gen 10+ / Equivalent | Intel Core i5-1135G7+ (Tiger Lake) |
| RAM | 8 GB | 16 GB |
| iGPU | Intel UHD Graphics | Intel Iris Xe Graphics |
| OS | Windows 10 / Ubuntu 20.04 | Windows 11 |

### Setup Virtual Environment & Dependensi Python
```powershell
python -m venv venv
venv\Scripts\activate

# Untuk Fine-Tuning (GPU Training):
pip install -r Requirements/requirementFineTuning.txt

# Atau untuk Inference (Low-Power / OpenVINO):
pip install -r Requirements/requirementInference.txt
```

### Kelas Deteksi (`dataset.yaml`)
| ID | Kelas | Deskripsi |
|---|---|---|
| 0 | `fire` | Api / nyala api yang terlihat |
| 1 | `light` | Cahaya terang (pembeda dari api) |
| 2 | `nonfire` | Objek bukan api (negatif / background) |
| 3 | `smoke` | Asap |

### Hyperparameter Training Default (`FineTuning/RunTraining.py`)
| Parameter | Nilai | Keterangan |
|---|---|---|
| `epochs` | 35 | Jumlah epoch pelatihan |
| `batch` | -1 | Auto-batch (menyesuaikan VRAM GPU) |
| `imgsz` | 640 | Resolusi input gambar (640×640 piksel) |
| `device` | 0 | GPU pertama (index 0) |
| `task` | detect | Mode object detection |

### Perintah Pipeline Python
```powershell
# 1. Cek GPU CUDA
python Utils/checkCUDA.py

# 2. Fine-tuning model YOLOv26m (35 epoch -> Models/best.pt)
python FineTuning/RunTraining.py

# 3. Evaluasi akurasi (mAP50, mAP75, mAP50-95)
python FineTuning/val.py

# 4. Ekspor model multi-backend (ONNX, OpenVINO IR, TensorRT)
python Utils/export_all.py --weights result/finetune/yolov26m_FireAndSmoke/weights/best.pt --output-dir Models --formats onnx openvino tensorrt

# 5. Ekspor OpenVINO saja (opsional)
python Utils/export.py

# 6. Inferensi webcam Python (low-power OpenVINO + fallback PyTorch)
python Inference/webcamLaptop.py --conf 0.35 --imgsz 640 --backend auto --device cpu
```

---

## 📝 Catatan Penting

- **File rilis binary (`Release/`), output build (`bin/`, `obj/`), dan model ekspor berukuran besar (`Models/best.onnx`, `Models/best_openvino_model/`, `Models/kaggle/`)** tidak disimpan langsung di riwayat Git karena melebihi batas ukuran file GitHub. Seluruh aplikasi siap pakai dan model terbundel dapat diunduh langsung melalui **[GitHub Releases v2.0.0](https://github.com/iFadkoko/Deteksi-api-menggunakan-Yolo26m/releases/tag/v2.0.0)**.
- **Dataset** dan **virtual environment (`venv/`)** juga dikecualikan melalui `.gitignore`.
- Folder `Result/` akan terbentuk otomatis saat pelatihan Ultralytics dijalankan.
