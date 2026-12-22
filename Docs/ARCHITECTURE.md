# Arsitektur Teknis — FireGuard AI v1.0 (YOLOv26m Multi-Backend)

Dokumen ini mendokumentasikan arsitektur perangkat lunak, pipeline inferensi AI multi-backend, deteksi hardware adaptif, sistem tema dinamis, manajemen media real-time, serta alur rilis dan distribusi installer untuk aplikasi desktop **FireGuard AI**.

---

## 1. Tujuan Desain

1. **Ringan & Native di Windows:** Aplikasi dibangun menggunakan **C# (.NET 8 WPF x64)** agar konsumsi RAM/CPU lebih rendah dan mudah didistribusikan sebagai satu paket `.exe` portable maupun Windows Installer tanpa meminta pengguna menginstal Python/PyTorch/Conda.
2. **Kompatibilitas Multi-Platform Hardware:** Mendukung akselerasi **ONNX Runtime (DirectML)** untuk semua GPU DX12 (NVIDIA/AMD/Intel), **OpenVINO™ IR** untuk perangkat low-power Intel CPU/iGPU, **NVIDIA TensorRT / CUDA** (dengan fallback DirectML otomatis jika SDK opsional belum terpasang), dan **ONNX CPU Multi-Thread** sebagai fallback portabel 100%.
3. **Tema Desain Adaptif Berbasis Vendor Hardware:** Antarmuka dark mode (`#0B0D11` / `#12161D`) dengan aksen warna otomatis sesuai platform yang aktif:
   - **NVIDIA Green (`#76B900` / `#8EE000`)** — saat menggunakan GPU NVIDIA (DirectML / TensorRT / CUDA).
   - **AMD Red (`#ED1C24` / `#FF4A52`)** — saat menggunakan GPU/CPU AMD.
   - **Intel Blue (`#0071C5` / `#00A2FF`)** — saat menggunakan GPU/CPU Intel atau backend OpenVINO.
4. **Ketahanan Produksi (Resilience):** Dilengkapi fallback berantai antar-backend, **NaN/Infinity Guard** pada post-processing koordinat bounding box (mengatasi anomali numerik OpenVINO), serta warmup otomatis sebelum loop inferensi.

---

## 2. Diagram Arsitektur Sistem

```mermaid
flowchart TD
    subgraph UI["Layer Antarmuka (WPF / MVVM)"]
        MW["MainWindow.xaml<br/>(Live Monitor • Hardware • Logs)"]
        VM["MainViewModel.cs<br/>(CommunityToolkit.Mvvm)"]
        TM["ThemeManager.cs<br/>(Dynamic ResourceDictionary)"]
    end

    subgraph HW["Layer Hardware & Konfigurasi"]
        HD["HardwareDetector.cs<br/>(WMI GPU/CPU/RAM + SDK Probe)"]
        CFG["AppSettings.cs<br/>(%LocalAppData%/FireGuardAI/settings.json)"]
    end

    subgraph MEDIA["Layer Media & Visualisasi"]
        FS["FrameSourceManager.cs<br/>(Webcam DShow • Video • Image • RTSP)"]
        OR["OverlayRenderer.cs<br/>(Bounding Box • Corner Accents • Snapshot)"]
    end

    subgraph INF["Layer Inferensi Multi-Backend"]
        EM["InferenceEngineManager.cs<br/>(Fallback Chain + Warmup + Lock)"]
        PRE["YoloPreprocessor.cs<br/>(Letterbox + BGR→RGB + CHW Float32)"]
        POST["YoloPostProcessor.cs<br/>(NaN Guard + Class-Aware NMS)"]
        B1["OnnxDirectMlBackend<br/>(DX12: NVIDIA/AMD/Intel)"]
        B2["OpenVinoBackend<br/>(IR XML/BIN: CPU/GPU/AUTO)"]
        B3["TensorRtBackend<br/>(NVIDIA TRT / DirectML Fallback)"]
        B4["OnnxCpuBackend<br/>(ORT Multi-Thread CPU)"]
    end

    MW <--> VM
    VM --> TM
    VM --> HD
    VM --> CFG
    VM --> FS
    VM --> OR
    VM --> EM
    EM --> B1 & B2 & B3 & B4
    B1 & B2 & B3 & B4 --> PRE
    B1 & B2 & B3 & B4 --> POST
```

---

## 3. Pipeline Inferensi YOLOv26m

Model hasil fine-tuning (`best.pt`) memiliki **4 kelas objek**:

| Class ID | Label | Warna Visualisasi | Peran Sistem |
|----------|-------|-------------------|--------------|
| `0` | `fire` | Merah (`#FF3B30`) | Pemicu peringatan bahaya (*Fire Alert*), bunyi alert opsional, dan *auto-snapshot* |
| `1` | `light` | Kuning (`#FACC15`) | Membedakan sumber cahaya lampu/pantulan dari api asli (reduksi *false positive*) |
| `2` | `nonfire` | Biru Muda (`#38BDF8`) | Objek latar non-api |
| `3` | `smoke` | Ungu (`#A855F7`) | Pelacakan gumpalan asap sebagai indikator dini kebakaran |

### Tahapan Per Frame

```mermaid
flowchart LR
    A["Frame BGR<br/>(Webcam/Video/Image/RTSP)"] --> B["Letterbox Resize<br/>(320/480/640 × 320/480/640)"]
    B --> C["BGR → RGB<br/>Normalisasi 0..1 (CHW)"]
    C --> D["Active IInferenceBackend<br/>(DirectML / OpenVINO / TRT / CPU)"]
    D --> E["Raw Output Tensor<br/>[1, 8, 8400] atau [1, N, 6]"]
    E --> F["NaN / Inf Filter<br/>+ Un-letterbox Clamping"]
    F --> G["Class-Aware NMS<br/>(IoU Threshold)"]
    G --> H["OverlayRenderer<br/>+ Frozen BitmapSource → UI"]
```

### Detail Teknis Kritis
- **`YoloPreprocessor.cs`**: Menggunakan `unsafe` pointer iteration untuk konversi BGR→RGB dan penyusunan buffer planar CHW `float32` tanpa alokasi memori berlebih per frame. Padding letterbox memakai warna standar Ultralytics `(114, 114, 114)`.
- **`YoloPostProcessor.cs`**: Secara otomatis mengenali **dua format tensor output** YOLO:
  1. Standard head `[1, 4 + numClasses, numAnchors]` (mis. `[1, 8, 8400]` pada YOLOv26m).
  2. End-to-end NMS head `[1, N, 6]` (`[x1, y1, x2, y2, score, classId]`).
  Setiap koordinat dan skor diverifikasi dengan `float.IsFinite()` sebelum memasuki tahap *un-letterbox* dan *Class-Aware Non-Maximum Suppression (NMS)*.
- **OpenVINO Dynamic Shape Reshape**: File IR `best_openvino_model/best.xml` hasil ekspor dinamis `[?, 3, ?, ?]` di-reshape secara eksplisit saat *load* ke `PartialShape(1, 3, inputSize, inputSize)` agar sesuai dengan resolusi yang dipilih pengguna (`320`, `480`, atau `640`).

---

## 4. Rantai Fallback Multi-Backend (`InferenceEngineManager`)

| Mode Dipilih | Urutan Prioritas Fallback | Format Model Utama |
|--------------|---------------------------|--------------------|
| `Auto` | Sesuai rekomendasi `HardwareDetector` (NVIDIA → TRT/DirectML, AMD → DirectML, Intel → OpenVINO) | `best.onnx` / `best.xml` |
| `TensorRt` | `TensorRT (DirectML Fallback)` → `DirectML` → `OpenVINO` → `CPU` | `best.onnx` |
| `DirectML` | `DirectML` → `OpenVINO` → `CPU` | `best.onnx` |
| `OpenVino` | `OpenVINO (AUTO/CPU/GPU)` → `DirectML` → `CPU` | `best_openvino_model/best.xml` |
| `Cpu` | `ONNX CPU` → `OpenVINO` | `best.onnx` |

Setiap backend melewati `Warmup()` sebelum loop kamera dimulai untuk menghilangkan lonjakan latensi pada frame pertama (*cold start*).

---

## 5. Deteksi Hardware & Mesin Tema Dinamis

`HardwareDetector.cs` melakukan kueri WMI pada Windows:
- `Win32_VideoController`: Mendeteksi seluruh GPU, memprioritaskan GPU diskrit (NVIDIA > AMD > Intel > Virtual/Basic), dan membaca VRAM akurat via `nvidia-smi` untuk kartu NVIDIA (karena `AdapterRAM` WMI terbatas `uint32` 4 GB).
- `Win32_Processor`: Membaca nama CPU, vendor, jumlah *physical cores*, dan *logical threads*.
- `Win32_ComputerSystem`: Membaca total RAM sistem.
- Probe runtime DLL & variabel lingkungan untuk `DirectML.dll`, `openvino_c.dll`, `CUDA_PATH`, dan `nvinfer*.dll` / `onnxruntime_providers_tensorrt.dll`.

`ThemeManager.cs` mengganti `ResourceDictionary` aksen (`AccentNvidia.xaml`, `AccentAmd.xaml`, atau `AccentIntel.xaml`) secara *live* di `Application.Current.Resources.MergedDictionaries` tanpa perlu restart aplikasi.

---

## 6. Struktur Proyek

```text
Deteksi-api-menggunakan-Yolo26m/
├── App/
│   ├── FireGuardAI.sln
│   └── FireGuardAI/
│       ├── Assets/app.ico
│       ├── Converters/ValueConverters.cs
│       ├── Core/
│       │   ├── Hardware/HardwareDetector.cs
│       │   ├── Inference/
│       │   │   ├── IInferenceBackend.cs
│       │   │   ├── InferenceEngineManager.cs
│       │   │   ├── YoloPreprocessor.cs
│       │   │   ├── YoloPostProcessor.cs
│       │   │   └── Backends/
│       │   │       ├── OnnxDirectMlBackend.cs
│       │   │       ├── OnnxCpuBackend.cs
│       │   │       ├── OpenVinoBackend.cs
│       │   │       └── TensorRtBackend.cs
│       │   ├── Media/
│       │   │   ├── FrameSourceManager.cs
│       │   │   └── OverlayRenderer.cs
│       │   └── Models/
│       │       ├── AppSettings.cs
│       │       ├── DetectionResult.cs
│       │       ├── HardwareProfile.cs
│       │       └── InferenceMetrics.cs
│       ├── Themes/
│       │   ├── DarkBase.xaml
│       │   ├── AccentNvidia.xaml
│       │   ├── AccentAmd.xaml
│       │   ├── AccentIntel.xaml
│       │   └── ThemeManager.cs
│       ├── ViewModels/MainViewModel.cs
│       ├── App.xaml / App.xaml.cs
│       └── MainWindow.xaml / MainWindow.xaml.cs
├── Assets/SampleMedia/                 # Sampel gambar uji realistis
├── Design/
│   ├── build_figcraft_design.py        # Script generator desain FigCraft
│   ├── FireGuard_UI_Design.figcraft    # File desain master FigCraft
│   └── exports/                        # PNG render tiap layar & overview
├── Docs/
│   ├── ARCHITECTURE.md                 # Dokumen arsitektur teknis (file ini)
│   ├── Buku_Panduan_FireGuard_AI.docx  # Manual pengguna editable (WordCraft)
│   ├── Buku_Panduan_FireGuard_AI.pdf   # Manual pengguna rilis PDF
│   └── screenshots/                    # Screenshot asli aplikasi jadi
├── Installer/
│   └── FireGuardAI.iss                 # Script installer Inno Setup 6
├── Models/
│   ├── best.onnx                       # Model YOLOv26m ONNX (static 640×640)
│   └── best_openvino_model/            # Model YOLOv26m OpenVINO IR (.xml/.bin)
├── Release/
│   ├── Portable/FireGuardAI/           # Rilis portable self-contained win-x64
│   └── Installer/                      # Output FireGuardAI-Setup-1.0.0-win-x64.exe
└── Utils/
    └── export_all.py                   # Utilitas ekspor multi-backend (.pt → ONNX/OV/TRT)
```

---

## 7. Pipeline Build, Export Model, & Packaging

1. **Ekspor Model Multi-Backend:**
   ```powershell
   python Utils/export_all.py --weights result/finetune/yolov26m_FireAndSmoke/weights/best.pt --output-dir Models --formats onnx openvino tensorrt
   ```
2. **Publish Self-Contained Portable (`win-x64`):**
   ```powershell
   dotnet publish App/FireGuardAI/FireGuardAI.csproj -c Release -r win-x64 --self-contained true -o Release/Portable/FireGuardAI
   ```
3. **Bundling Aset Model:** Salin `Models/best.onnx`, `Models/best_openvino_model/`, dan `Assets/SampleMedia/` ke dalam folder rilis portable.
4. **Kompilasi Installer Windows (`.exe`):**
   ```powershell
   ISCC.exe Installer/FireGuardAI.iss
   ```
   Output: `Release/Installer/FireGuardAI-Setup-1.0.0-win-x64.exe`.
