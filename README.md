# FireGuard AI

**Real-Time Fire & Smoke Detection Desktop Platform — Windows x64 (.NET 8 WPF)**

[![Release v2.0.0](https://img.shields.io/badge/Release-v2.0.0-76B900?style=flat-square)](https://github.com/iFadkoko/Deteksi-api-menggunakan-Yolo26m/releases/tag/v2.0.0)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-0071C5?style=flat-square)](https://github.com/iFadkoko/Deteksi-api-menggunakan-Yolo26m/releases/tag/v2.0.0)
[![Runtime](https://img.shields.io/badge/Runtime-.NET%208%20WPF%20%7C%20C%23-1E1E22?style=flat-square)](App/FireGuardAI.sln)
[![Inference](https://img.shields.io/badge/Backends-DirectML%20%7C%20OpenVINO%20%7C%20TensorRT%20%7C%20CPU-ED1C24?style=flat-square)](Docs/ARCHITECTURE.md)
[![Design](https://img.shields.io/badge/Design-FigCraft%20v2%20%7C%200px%20Obsidian-111113?style=flat-square)](Design/v2/DESIGN_SYSTEM_V2.md)
[![Instagram](https://img.shields.io/badge/Model%20Access-%40______ifad-17171A?style=flat-square&logo=instagram&logoColor=white)](https://www.instagram.com/___ifad/)

---

**FireGuard AI v2.0.0** adalah platform deteksi kebakaran dan asap real-time berbasis **YOLO** yang dibangun sebagai aplikasi desktop Windows ringan (**C# .NET 8 WPF**). Aplikasi ini dirancang dengan disiplin visual industrial (**0px sharp obsidian geometry**), mendukung akselerasi perangkat keras lintas platform (`DirectML`, `OpenVINO IR`, `NVIDIA TensorRT`, dan `CPU Multi-Thread`), serta menampilkan *viewport* kamera bersih dengan grafik performa FPS eksternal.

### Unduh Rilis v2.0.0 (Windows x64)

| Paket Rilis | Ukuran | Deskripsi | Tautan |
|---|---:|---|---|
| **Windows Installer** (`FireGuardAI-Setup-2.0.0-win-x64.exe`) | 251.94 MB | Instalasi lengkap dengan shortcut Desktop, Start Menu, dan Uninstaller. | [Unduh Installer](https://github.com/iFadkoko/Deteksi-api-menggunakan-Yolo26m/releases/download/v2.0.0/FireGuardAI-Setup-2.0.0-win-x64.exe) |
| **Portable Edition** (`FireGuardAI-Portable-2.0.0-win-x64.zip`) | 280.70 MB | Tanpa instalasi — ekstrak dan langsung jalankan `FireGuardAI.exe`. | [Unduh Portable](https://github.com/iFadkoko/Deteksi-api-menggunakan-Yolo26m/releases/download/v2.0.0/FireGuardAI-Portable-2.0.0-win-x64.zip) |
| **Catatan Rilis & SHA-256** | — | Ringkasan perubahan v2.0.0 dan verifikasi checksum file. | [Halaman Rilis](https://github.com/iFadkoko/Deteksi-api-menggunakan-Yolo26m/releases/tag/v2.0.0) |

![FireGuard AI v2 — Live Monitor NVIDIA Green](Docs/screenshots/v2/02_live_monitor_nvidia_fire.png)

---

## 01 — AI Model Architecture & Evaluation Metrics

Aplikasi ini mendukung dua edisi model deteksi 4 kelas (`fire`, `light`, `nonfire`, `smoke`):

- **Standard Edition (`YOLO26m`)** — Terbundel langsung di paket rilis publik agar aplikasi dapat langsung dijalankan untuk pengujian awal dan penggunaan ringan.
- **Flagship High-Precision Edition (`YOLO26x` — Trained on Kaggle)** — Model generasi lanjutan yang dikembangkan dan dilatih secara khusus di Kaggle menggunakan komputasi Dual-GPU selama 50 epoch (`55.6M` parameter, `193.9 GFLOPs`). Dirancang dengan ketahanan lebih tinggi terhadap asap tipis, cahaya pengecoh (`light`), serta skenario latar kompleks (`nonfire`).

### Perbandingan Akurasi Terverifikasi

| Metrik Evaluasi | Standard — `YOLO26m` | Flagship — `YOLO26x` (Kaggle) | Peningkatan |
|---|---:|---:|---:|
| **Konfigurasi Training** | 35 epoch · Single GPU | **50 epoch · Dual GPU (Kaggle)** | — |
| **Kompleksitas Model** | Medium (~20M params) | **55.6M params · 193.9 GFLOPs** | — |
| **mAP@0.50 (All Classes)** | `58.0%` | **`70.9%`** | **+12.9%** |
| **mAP@0.50–0.95** | `31.5%` | **`40.3%`** | **+8.8%** |
| **Precision (Box)** | `63.2%` | **`71.8%`** | **+8.6%** |
| **Recall (Box)** | `54.2%` | **`67.9%`** | **+13.7%** |
| **F1-Score (Optimal)** | `0.57` (@ conf `0.246`) | **`0.68`** (@ conf `0.280`) | **+0.11** |
| **AP@0.50 — `fire`** | `70.8%` | **`79.8%`** | **+9.0%** |
| **AP@0.50 — `light`** | `63.1%` | **`73.8%`** | **+10.7%** |
| **AP@0.50 — `nonfire`** | `58.4%` | **`71.0%`** | **+12.6%** |
| **AP@0.50 — `smoke`** | `39.7%` | **`58.2%`** | **+18.5%** |

*Catatan: Angka evaluasi diambil langsung dari kurva Precision-Recall, F1-Confidence, dan log pelatihan masing-masing model pada 4 kelas target (`fire`, `light`, `nonfire`, `smoke`).*

### Kurva Evaluasi — Flagship `YOLO26x` (Kaggle)

| Precision-Recall Curve (`mAP@0.50 = 0.707`, Peak `0.709`) | F1-Confidence Curve (`F1 = 0.68 @ conf 0.280`) |
|---|---|
| ![YOLO26x Kaggle Precision-Recall Curve](Docs/benchmarks/yolo26x_kaggle_pr_curve.png) | ![YOLO26x Kaggle F1-Confidence Curve](Docs/benchmarks/yolo26x_kaggle_f1_curve.png) |

> [!TIP]
> **Akses Model High-Precision & Konsultasi Implementasi**
> Paket rilis publik menyertakan model **Standard (`YOLO26m`)** agar aplikasi siap langsung digunakan. Apabila Anda membutuhkan performa deteksi yang lebih akurat untuk skenario nyata, ingin menguji versi **High-Precision (`YOLO26x` — Kaggle)**, atau butuh panduan menyesuaikan konfigurasi model (`ONNX`, `OpenVINO`, maupun `TensorRT`) dengan lingkungan kamera Anda, silakan hubungi saya langsung melalui Instagram **[@___ifad](https://www.instagram.com/___ifad/)**.

---

## 02 — Key Capabilities

| Kapabilitas | Ringkasan Teknis |
|---|---|
| **One-Time First-Run Calibration** | Wizard konfigurasi perangkat keras muncul sekali saja saat instalasi pertama (`firstRunComplete: true` di `%AppData%\FireGuardAI\config.json`). Mendeteksi CPU, GPU, status *Dedicated GPU*, dan profil daya. |
| **Clean Camera Viewport** | Area preview kamera bebas dari overlay FPS, badge `ACTIVE`/`IDLE`, maupun label resolusi. Hanya *bounding box* tajam `0px` (`FIRE` / `SMOKE`) yang digambar di atas frame. |
| **External 3-Zone FPS Line Chart** | Grafik throughput real-time di luar viewport dengan pewarnaan ambang batas otomatis: **Merah (`< 5 FPS` — Critical)**, **Kuning (`5–30 FPS` — Caution)**, dan **Hijau (`>= 30 FPS` — Nominal)**. |
| **Non-Blocking Camera Probe (4K → 320×240)** | Enumerasi pin **DirectShow COM (`IAMStreamConfig`)** pada 10 standar resolusi (`3840×2160` hingga `320×240`). Mode yang tidak didukung sensor webcam otomatis dikunci (`UNSUPPORTED BY DEVICE`). |
| **Multi-Backend Hardware Acceleration** | Mendukung `ONNX Runtime (DirectML)`, `OpenVINO IR` (dengan *NaN guard*), `NVIDIA TensorRT / CUDA`, serta `ONNX CPU Multi-Thread` dengan *fallback* otomatis. |
| **Adaptive Platform Accent Themes** | Aksen antarmuka menyesuaikan perangkat keras secara otomatis atau manual: **NVIDIA (`#76B900`)**, **AMD (`#ED1C24`)**, dan **Intel (`#0071C5`)**. |
| **Full Capture & Audit Controls** | Mendukung **Webcam (DirectShow)**, **File Video**, **Gambar**, dan **RTSP CCTV**, slider Confidence/IoU, ukuran tensor (`320` / `480` / `640`), filter 4 kelas, *auto-snapshot*, *audible hazard chime* independen, serta ekspor log **CSV**. |

---

## 03 — Interface & Feature Walkthrough

### 3.1 One-Time First-Run Hardware & Discharge Wizard
Muncul pada peluncuran perdana untuk memetakan kemampuan perangkat secara otomatis sebelum masuk ke ruang kerja utama:
- **01 // Detected Host Hardware:** Membaca informasi CPU, GPU, VRAM, versi driver, dan ketersediaan runtime (`DirectML`, `CUDA/TRT`, `OpenVINO`).
- **02 // Dedicated GPU Confirmation:** Konfirmasi langsung penggunaan *Dedicated GPU* (`YES`) atau mode *Integrated GPU / CPU Only* (`NO`).
- **03 // Power & Battery Discharge Profile:** Pilihan profil termal dan batas laju frame (`AC / Max Performance` tanpa batas, `Balanced / Hybrid` 30 FPS, atau `Battery / Low Discharge` 15 FPS).
- **04 // Auto-Configured Engine Summary:** Ringkasan konfigurasi optimal yang disimpan ke `%AppData%\FireGuardAI\config.json` dan tetap dapat disesuaikan kapan saja di menu **Settings**.

![One-Time First-Run Hardware & Discharge Wizard](Docs/screenshots/v2/01_live_wizard.png)

### 3.2 Live Monitor — Clean Viewport & External 3-Zone FPS Chart
Ruang kerja pemantauan utama dengan **Left Sidebar (`220px`)** dan ikon vektor geometris:
- Frame kamera ditampilkan tanpa elemen pengganggu di dalamnya; status bahaya (`FIRE DETECTED` / `NO FIRE — SCENE CLEAR`) berada pada bar terpisah di bawah viewport bersama pemilih sumber (`WEBCAM`, `VIDEO`, `IMAGE`, `RTSP`).
- Grafik **Real-Time Inference Throughput** (jendela 60 detik) berada di luar preview dengan statistik `MIN`, `AVG`, `MAX`, `LAT`, skala sumbu Y dinamis, serta *gutter* label kanan yang bersih.
- Panel kanan memuat hitungan deteksi, latensi inferensi, slider Confidence & NMS IoU, ukuran input tensor, filter 4 kelas, dan daftar event terbaru beserta tombol `EXPORT CSV`.

![Live Monitor — NVIDIA Green](Docs/screenshots/v2/02_live_monitor_nvidia_fire.png)

### 3.3 Cameras & Resolution Capability Matrix (4K UHD → 320×240)
Menguji kemampuan asli sensor webcam menggunakan enumerasi **Windows DirectShow COM (`IAMStreamConfig`)** tanpa memblokir stream:
- Mencakup 10 standar resolusi: `3840×2160` (4K UHD), `2560×1440` (QHD), `1920×1080` (FHD), `1600×900` (HD+), `1280×720` (HD), `960×540` (qHD), `800×600` (SVGA), `640×480` (VGA), `480×360` (nHD), dan `320×240` (QVGA).
- Mode yang ditolak perangkat keras otomatis diredupkan, diberi ikon kunci, dan tombol pilihnya dinonaktifkan (`UNSUPPORTED BY DEVICE`).
- Tombol `RE-PROBE HARDWARE` aman digunakan ketika webcam sedang aktif dengan mekanisme pelepasan sementara dan penyambungan ulang otomatis.

![Cameras & Resolution Capability Matrix](Docs/screenshots/v2/03_live_cameras_matrix.png)

### 3.4 Active Settings & Hardware Configuration
Seluruh parameter perangkat keras dan model tersedia untuk disesuaikan kapan saja:
- Pengalih **Dedicated GPU** (`YES` / `NO` — mode `NO` otomatis memblokir DirectML & TensorRT dan beralih ke OpenVINO/CPU).
- Pemilihan langsung backend inferensi (`DirectML`, `TensorRT / CUDA`, `OpenVINO IR`, `ONNX CPU`), profil daya, batas FPS, serta jumlah worker thread CPU.
- Pengaturan path file model (`.onnx`, `.xml`, `.engine`), folder snapshot, *Auto-Snapshot*, *Audible Hazard Chime* independen, tema aksen platform, serta tombol `RE-RUN FIRST-RUN WIZARD`.

![Active Settings & Hardware Configuration](Docs/screenshots/v2/04_live_settings_active.png)

### 3.5 Dynamic Multi-Platform Accent Themes
Tampilan berubah otomatis mengikuti vendor GPU atau dapat dipilih secara manual lewat kontrol `[AUTO | NV | AMD | INT]` di kaki sidebar:

| AMD Red (`#ED1C24`) — Radeon / Ryzen | Intel Blue (`#0071C5`) — OpenVINO / Iris Xe / Arc |
|---|---|
| ![Live Monitor — AMD Red](Docs/screenshots/v2/05_live_monitor_amd_red.png) | ![Live Monitor — Intel Blue](Docs/screenshots/v2/06_live_monitor_intel_blue.png) |

### 3.6 Telemetry Event Logs & Hardware Engine Matrix
Workspace khusus untuk audit riwayat deteksi dan inspeksi perangkat keras beserta ketersediaan runtime AI:

| Telemetry — Riwayat Deteksi, FPS & Ekspor CSV | Hardware — Matriks CPU/GPU, Daya & Backend |
|---|---|
| ![Telemetry Event Logs](Docs/screenshots/v2/07_live_telemetry.png) | ![Hardware Engine Matrix](Docs/screenshots/v2/08_live_hardware.png) |

### 3.7 Anti-Slop Design System v2 (FigCraft)
Seluruh tampilan dirancang terlebih dahulu di **FigCraft** dengan standar desain industrial: sudut tajam **`0px`** tanpa *rounded card* atau *pill badge*, palet **Neutral Obsidian** (`#050506` → `#1E1E22`), pasangan tipografi **`Segoe UI`** + **`Cascadia Mono`** (*tabular numerals*), serta **14 ikon vektor geometris** (`2px` *square-cap stroke*).

| Spesifikasi Design System v2 | Overview 5 Layar di FigCraft v2 |
|---|---|
| ![Design System Spec v2](Design/v2/exports/05_Design_System_Spec.png) | ![FigCraft v2 Overview](Design/v2/exports/FigCraft_v2_Overview.png) |

---

## 04 — Real-World Inference Benchmarks (Portable v2)

Hasil pengujian langsung pada **FireGuard AI v2 Portable** (`Release/Portable/FireGuardAI/FireGuardAI.exe`) menggunakan `sample_fire_industrial.jpg` (`640×640`, `conf=0.25`, 10 iterasi per backend):

| Backend | Perangkat Uji | Latensi Inferensi | Pure FPS | Full Pipeline FPS | Deteksi |
|---|---|---:|---:|---:|---|
| **ONNX DirectML (GPU)** | NVIDIA GeForce RTX 2060 SUPER (8 GB) | **15.07 ms** | **66.3 FPS** | **60.4 FPS** (`16.55 ms`) | `smoke 28.1%`, `fire 26.4%` |
| **OpenVINO (`AUTO`)** | Host CPU / iGPU | 382.23 ms | 2.6 FPS | 2.6 FPS (`384.13 ms`) | `smoke 28.1%`, `fire 26.4%` |
| **ONNX CPU Multi-Thread** | AMD Ryzen 3 3300X (4C/8T) | 427.43 ms | 2.3 FPS | 2.3 FPS (`430.61 ms`) | `smoke 28.1%`, `fire 26.4%` |

**Hasil Verifikasi Probe Webcam Fisik:** Diuji pada **`DV20 USB CAMERA`** (DirectShow) — selesai dalam **4.84 detik** (`EXIT=0`), mendeteksi **4 mode didukung** (`1920×1080`, `1280×720`, `640×480`, `320×240` — `MJPG @ 30 FPS`) dan otomatis mengunci **6 mode tidak didukung** (`4K UHD`, `QHD`, `HD+`, `qHD`, `SVGA`, `nHD`).

---

## 05 — Installation, CLI & Developer Build

### Opsi 1 — Windows Installer (End User)
1. Unduh **`FireGuardAI-Setup-2.0.0-win-x64.exe`** dari [GitHub Releases v2.0.0](https://github.com/iFadkoko/Deteksi-api-menggunakan-Yolo26m/releases/tag/v2.0.0).
2. Jalankan installer dan ikuti langkah *setup wizard*.
3. Buka **FireGuard AI** dari Start Menu atau Desktop, lalu selesaikan kalibrasi **First-Run Wizard**.

### Opsi 2 — Portable Edition (Tanpa Instalasi)
1. Unduh **`FireGuardAI-Portable-2.0.0-win-x64.zip`** dari [GitHub Releases v2.0.0](https://github.com/iFadkoko/Deteksi-api-menggunakan-Yolo26m/releases/tag/v2.0.0).
2. Ekstrak seluruh arsip `.zip` dan jalankan `FireGuardAI\FireGuardAI.exe`. Tidak memerlukan instalasi Python maupun .NET Runtime.

### Opsi 3 — Build dari Source Code (Developer)
Prasyarat: **.NET 8 SDK** (`win-x64`) dan (opsional) **Inno Setup 6**.

```powershell
git clone https://github.com/iFadkoko/Deteksi-api-menggunakan-Yolo26m.git
cd Deteksi-api-menggunakan-Yolo26m

# Build aplikasi WPF
dotnet build App/FireGuardAI/FireGuardAI.csproj -c Release

# Publish self-contained Portable
dotnet publish App/FireGuardAI/FireGuardAI.csproj -c Release -r win-x64 --self-contained true -o Release/Portable/FireGuardAI

# (Opsional) Build Installer Windows menggunakan Inno Setup 6
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" Installer/FireGuardAI.iss
```

### Argumen CLI Opsional

| Argumen | Keterangan |
|---|---|
| `--view <wizard\|monitor\|cameras\|telemetry\|hardware\|settings>` | Membuka langsung halaman tertentu |
| `--show-wizard` / `--skip-wizard` | Memaksa tampilkan atau lewati First-Run Wizard |
| `--backend <auto\|directml\|openvino\|tensorrt\|cpu>` | Memilih backend inferensi saat startup |
| `--theme <auto\|nvidia\|amd\|intel>` | Mengatur tema aksen hardware |
| `--model <path>` | Menentukan file model kustom (`.onnx`, `.xml`, atau `.engine`) |
| `--conf <float>` | Mengatur ambang confidence awal (default `0.25`) |
| `--demo-image <path>` | Menjalankan inferensi pada gambar sampel |
| `--benchmark <N> --bench-out <file>` | Mengukur rata-rata latensi dan FPS inferensi |
| `--config <path>` | Menggunakan file konfigurasi JSON terisolasi |

---

## 06 — Documentation, Structure & Companion Python Inference

### Dokumentasi Proyek

| Dokumen | Deskripsi |
|---|---|
| [Docs/ARCHITECTURE.md](Docs/ARCHITECTURE.md) | Arsitektur aplikasi C# WPF, diagram alur inferensi, mekanisme fallback backend, dan pipeline rilis |
| [Docs/Buku_Panduan_FireGuard_AI.pdf](Docs/Buku_Panduan_FireGuard_AI.pdf) | Buku panduan pengguna berbahasa Indonesia (PDF) |
| [Design/v2/DESIGN_SYSTEM_V2.md](Design/v2/DESIGN_SYSTEM_V2.md) | Spesifikasi token desain, palet obsidian, skala tipografi, grid, dan aturan anti-slop v2 |
| [Design/v2/FireGuard_UI_v2.figcraft](Design/v2/FireGuard_UI_v2.figcraft) | File desain native FigCraft v2 (5 layar 1440×900) |

### Struktur Direktori

```text
Deteksi-api-menggunakan-Yolo26m/
├── App/
│   ├── FireGuardAI.sln             # Solution Visual Studio (.NET 8 WPF)
│   └── FireGuardAI/
│       ├── Core/
│       │   ├── Hardware/           # HardwareDetector (CPU/GPU/VRAM/Power)
│       │   ├── Inference/          # Multi-backend (DirectML, OpenVINO, TensorRT, CPU)
│       │   ├── Media/              # CameraCapabilityProber (DirectShow COM), FrameSourceManager, OverlayRenderer
│       │   └── Models/             # AppSettings (config.json), HardwareProfile, InferenceMetrics
│       ├── Controls/               # FpsLineChart (3-zone real-time FPS chart)
│       ├── Themes/                 # DarkBase.xaml (0px), Icons.xaml (14 vektor), Accent Nvidia/AMD/Intel
│       ├── ViewModels/             # MainViewModel (MVVM)
│       └── Views/                  # FirstRunWizard, LiveMonitor, CamerasMatrix, Telemetry, Hardware, Settings
├── Assets/SampleMedia/             # Gambar sampel pengujian deteksi
├── Design/v2/                      # Desain FigCraft v2, DESIGN_SYSTEM_V2.md, dan ekspor PNG
├── Docs/
│   ├── benchmarks/                 # Kurva evaluasi model (PR & F1)
│   ├── screenshots/v2/             # Tangkapan layar aplikasi live v2
│   ├── ARCHITECTURE.md
│   └── Buku_Panduan_FireGuard_AI.pdf
├── Installer/FireGuardAI.iss       # Script Inno Setup 6 (Setup v2.0.0 .exe)
├── Inference/                      # Script inferensi Python (OpenVINO low-power)
├── Utils/                          # export_all.py, export.py, checkCUDA.py
├── Requirements/                   # Dependensi Python (Inference)
└── dataset.yaml                    # Definisi 4 kelas deteksi
```

### Companion Python Inference (Low-Power / OpenVINO)

| Komponen | Minimum | Rekomendasi |
|---|---|---|
| **Python** | `3.10` – `3.13` *(hindari 3.14+)* | **3.11** |
| **CPU / iGPU** | Intel Core i5 Gen 10+ / Intel UHD | Intel Core i5-1135G7+ / Iris Xe |
| **RAM / OS** | 8 GB · Windows 10 / Ubuntu 20.04 | 16 GB · Windows 11 |

```powershell
python -m venv venv
venv\Scripts\activate
pip install -r Requirements/requirementInference.txt

# Ekspor bobot model kustom (ONNX / OpenVINO IR / TensorRT)
python Utils/export_all.py --weights Models/best.pt --output-dir Models --formats onnx openvino tensorrt

# Inferensi webcam Python (OpenVINO + fallback PyTorch)
python Inference/webcamLaptop.py --conf 0.35 --imgsz 640 --backend auto --device cpu
```

### Kelas Deteksi (`dataset.yaml`)

| ID | Kelas | Deskripsi |
|---|---|---|
| `0` | `fire` | Nyala api yang terdeteksi secara visual |
| `1` | `light` | Sumber cahaya terang (pembeda dari nyala api) |
| `2` | `nonfire` | Objek bukan api / latar belakang negatif |
| `3` | `smoke` | Kepulan asap |

---

### Catatan & Kontak

- Repository publik difokuskan pada rilis aplikasi **FireGuard AI v2.0.0** beserta model **Standard (`YOLO26m`)** di paket rilis. Bobot model privat **High-Precision (`YOLO26x` — Kaggle)**, *pipeline fine-tuning*, file rilis biner, dan dataset dikecualikan melalui `.gitignore`.
- Untuk akses ke model **High-Precision (`YOLO26x` — Kaggle)**, diskusi implementasi, maupun kolaborasi teknis, silakan hubungi Instagram **[@___ifad](https://www.instagram.com/___ifad/)**.
