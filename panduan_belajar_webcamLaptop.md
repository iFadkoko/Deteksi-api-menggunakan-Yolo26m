# 🎓 Panduan Belajar: webcamLaptop.py
### Deteksi Kebakaran & Asap via Webcam — Penjelasan Lengkap

> [!NOTE]
> Panduan ini ditulis untuk kamu yang ingin memahami **setiap baris** di [webcamLaptop.py](file:///c:/Coding/TA/TUGAS%20AKHIR%20FINAL%20FORM/BELAJAR-PYTHON/webcamLaptop.py). Kita akan bahas dari yang paling dasar sampai yang paling advanced.

---

## 📋 Daftar Isi

1. [Gambaran Besar: Apa yang Dilakukan Kode Ini?](#1-gambaran-besar)
2. [Peta Alur Program](#2-peta-alur-program)
3. [Konsep Python yang Harus Dipahami](#3-konsep-python-yang-harus-dipahami)
4. [Penjelasan Import — Kenapa Library Ini Dipakai?](#4-penjelasan-import)
5. [CONFIG Dictionary — Pusat Pengaturan](#5-config-dictionary)
6. [Class ThreadedVideoCapture — Threading & Webcam](#6-class-threadedvideocapture)
7. [Class FPSCounter — Matematika Performa](#7-class-fpscounter)
8. [Fungsi Load Model — Strategi Fallback](#8-fungsi-load-model)
9. [Fungsi Warmup — Kenapa Harus Pemanasan?](#9-fungsi-warmup)
10. [Fungsi Draw Overlay — Computer Vision Dasar](#10-fungsi-draw-overlay)
11. [Main Loop — Jantung Program](#11-main-loop)
12. [Referensi & Sumber Belajar](#12-referensi)

---

## 1. Gambaran Besar

### Apa yang dilakukan kode ini?
Kode ini membuat **aplikasi real-time** yang:
1. 📷 Mengambil gambar dari webcam laptop secara terus-menerus
2. 🧠 Mengirim setiap frame ke **model AI (YOLOv26)** untuk mendeteksi **api** dan **asap**
3. 🖥️ Menampilkan hasilnya di layar dengan kotak deteksi (bounding box)
4. 📊 Menampilkan informasi performa (FPS, waktu inference)

### Kenapa kode ini ada?
Ini adalah bagian dari **Tugas Akhir** — membangun sistem deteksi kebakaran menggunakan AI. Alih-alih hanya mendeteksi dari gambar/video, kode ini memungkinkan deteksi **secara langsung (real-time)** dari webcam laptop.

### Apa dampaknya?
- **Tanpa kode ini**: Kamu hanya bisa deteksi dari file gambar/video yang sudah direkam
- **Dengan kode ini**: Sistem bisa mendeteksi api/asap **saat itu juga** → berguna untuk sistem peringatan dini kebakaran

---

## 2. Peta Alur Program

```mermaid
flowchart TD
    A["🚀 Program Dimulai"] --> B["⚙️ Parse Argumen CLI"]
    B --> C["🔧 Konfigurasi CPU Threads"]
    C --> D["📦 Load Model AI"]
    D --> D1{"Backend apa?"}
    D1 -->|auto| D2["Coba OpenVINO dulu"]
    D2 -->|Berhasil| D4["✅ Pakai OpenVINO"]
    D2 -->|Gagal/NaN| D3["⚠️ Fallback ke PyTorch"]
    D1 -->|openvino| D2
    D1 -->|pytorch| D3
    D3 --> D4
    D4 --> E["🔥 Warmup Model"]
    E --> F["📷 Buka Webcam"]
    F --> G{"Threaded?"}
    G -->|Ya| H["Thread terpisah untuk capture"]
    G -->|Tidak| I["Capture biasa"]
    H --> J["🔄 Loop Utama"]
    I --> J
    J --> K["Baca Frame"]
    K --> L["🧠 Inference AI"]
    L --> M["Filter NaN"]
    M --> N["🎨 Gambar Bounding Box"]
    N --> O["📊 Tampilkan FPS Overlay"]
    O --> P["🖥️ Tampilkan di Layar"]
    P --> Q{"Tombol ditekan?"}
    Q -->|Q| R["🛑 Berhenti"]
    Q -->|S| S["📸 Screenshot"]
    Q -->|Lainnya| J
    S --> J
    R --> T["📊 Tampilkan Statistik"]
    T --> U["🧹 Cleanup & Selesai"]
```

---

## 3. Konsep Python yang Harus Dipahami

### 3.1 Docstring (Baris 1-22)

```python
"""
Ini adalah docstring — dokumentasi multi-line
"""
```

**Kenapa ada?** Docstring menjelaskan apa yang dilakukan file/fungsi/kelas. Ini adalah **kebiasaan baik** dalam pemrograman profesional.

**Dampaknya:** Tanpa docstring, orang lain (atau kamu di masa depan) akan bingung membaca kode.

**Referensi:** [PEP 257 — Docstring Conventions](https://peps.python.org/pep-0257/)

---

### 3.2 Import Statement (Baris 24-33)

```python
import os          # Operasi file/folder
import sys         # Sistem (exit, path)
import cv2         # OpenCV — computer vision
import time        # Pengukuran waktu
import threading   # Multi-threading
import argparse    # Parsing argumen command line
import numpy as np # Komputasi numerik (array/matrix)
import torch       # PyTorch — deep learning framework
from collections import deque    # Data structure khusus
from ultralytics import YOLO     # Library YOLO (object detection)
```

**Konsep Python:**
- `import X` → mengimpor seluruh module
- `import X as Y` → mengimpor dengan alias (singkatan)
- `from X import Y` → mengimpor hanya bagian tertentu

> [!IMPORTANT]
> Setiap `import` punya **alasan spesifik**. Tidak ada yang sia-sia. Lihat tabel di bawah.

| Library | Fungsi dalam Kode | Kenapa Dipilih |
|---------|-------------------|----------------|
| `os` | Cek file ada/tidak, buat folder | Bawaan Python, standar untuk operasi filesystem |
| `sys` | `sys.exit(1)` — keluar program saat error | Bawaan Python, standar untuk kontrol program |
| `cv2` (OpenCV) | Buka webcam, tampilkan video, gambar teks/kotak | Library **#1 dunia** untuk computer vision |
| `time` | Ukur waktu inference, buat timestamp screenshot | Bawaan Python |
| `threading` | Jalankan webcam capture di thread terpisah | Bawaan Python, untuk menghindari bottleneck |
| `argparse` | Parsing `--conf 0.5 --imgsz 640` dari command line | Bawaan Python, standar untuk CLI apps |
| `numpy` | Buat gambar dummy (array 3D), operasi matematika | Library **#1 dunia** untuk komputasi numerik |
| `torch` | `no_grad()`, `set_num_threads()`, cek NaN | Framework deep learning dari Meta/Facebook |
| `deque` | Menyimpan N timestamp terakhir untuk hitung FPS | Lebih efisien dari list biasa untuk sliding window |
| `YOLO` | Load model, jalankan inference (deteksi objek) | Library resmi dari Ultralytics untuk YOLO |

---

### 3.3 Dictionary sebagai Config (Baris 39-65)

```python
CONFIG = {
    "pytorch_model": "result/finetune/.../best.pt",
    "conf_threshold": 0.35,
    "imgsz": 640,
    ...
}
```

**Konsep Python:** Dictionary (`dict`) — struktur data key-value.

**Kenapa pakai dict, bukan variabel biasa?**

```python
# ❌ Cara buruk — variabel terpisah-pisah
conf_threshold = 0.35
imgsz = 640
camera_id = 0

# ✅ Cara baik — satu tempat terpusat
CONFIG = {
    "conf_threshold": 0.35,
    "imgsz": 640,
    "camera_id": 0,
}
```

**Dampaknya:**
- Semua pengaturan ada di **satu tempat** → mudah diubah
- Bisa dipass ke fungsi sebagai **satu parameter** → `load_model(CONFIG)`
- Kode lebih **terorganisir** dan **profesional**

**Penjelasan setiap config:**

| Key | Value | Artinya |
|-----|-------|---------|
| `pytorch_model` | path ke `.pt` | Lokasi file model AI (format PyTorch) |
| `openvino_model` | path ke folder | Lokasi model dalam format OpenVINO (versi lebih cepat) |
| `conf_threshold` | `0.35` | AI harus **minimal 35% yakin** sebelum bilang "ini api/asap" |
| `imgsz` | `640` | Ukuran gambar yang dikirim ke AI (640×640 piksel) |
| `device` | `"cpu"` | Jalankan di CPU (bukan GPU, karena laptop tidak ada NVIDIA) |
| `backend` | `"auto"` | Otomatis pilih mesin inference terbaik |
| `camera_id` | `0` | Webcam pertama (0 = default) |
| `camera_width/height` | `640/480` | Resolusi webcam (VGA) |
| `camera_fps` | `30` | Target 30 frame per detik dari webcam |
| `warmup_runs` | `3` | Jalankan 3 kali inference dummy sebelum mulai |
| `show_fps` | `True` | Tampilkan info FPS di layar |
| `max_det` | `20` | Maksimal 20 objek terdeteksi per frame |
| `num_threads` | `8` | Gunakan 8 thread CPU (i5-1135G7 = 4 core, 8 thread) |
| `threaded_capture` | `True` | Webcam capture di thread terpisah |

---

## 4. Penjelasan Import — Lebih Dalam

### 4.1 OpenCV (`cv2`)

**Apa itu?** Library open-source untuk **Computer Vision** (pemrosesan gambar & video).

**Referensi:** [docs.opencv.org](https://docs.opencv.org/)

**Fungsi yang dipakai dalam kode ini:**

```python
# Membuka webcam
cv2.VideoCapture(0, cv2.CAP_DSHOW)

# Mengatur properti webcam
cap.set(cv2.CAP_PROP_FRAME_WIDTH, 640)
cap.set(cv2.CAP_PROP_FRAME_HEIGHT, 480)
cap.set(cv2.CAP_PROP_FPS, 30)
cap.set(cv2.CAP_PROP_BUFFERSIZE, 1)

# Membaca frame dari webcam
ret, frame = cap.read()

# Menggambar kotak & teks di frame
cv2.rectangle(overlay, (10, 10), (340, 140), (0, 0, 0), -1)
cv2.putText(frame, "FPS: 15.0", (20, 38), font, 0.7, (0,255,100), 2)
cv2.addWeighted(overlay, 0.6, frame, 0.4, 0, frame)  # Transparansi

# Menampilkan frame di window
cv2.imshow("Window Title", frame)

# Menunggu input keyboard
key = cv2.waitKey(1) & 0xFF

# Menyimpan gambar ke file
cv2.imwrite("screenshot.jpg", frame, [cv2.IMWRITE_JPEG_QUALITY, 95])

# Cleanup
cv2.destroyAllWindows()
```

> [!TIP]
> `cv2.CAP_DSHOW` = **DirectShow**, API khusus Windows untuk mengakses webcam. Di Linux, kamu tidak perlu ini.

---

### 4.2 PyTorch (`torch`)

**Apa itu?** Framework deep learning buatan Meta (Facebook). Dipakai untuk membangun, melatih, dan menjalankan model AI.

**Referensi:** [pytorch.org](https://pytorch.org/)

**Fungsi yang dipakai:**

```python
# Mengatur jumlah thread CPU untuk komputasi
torch.set_num_threads(8)

# Menonaktifkan gradient tracking (hemat memori, lebih cepat)
with torch.no_grad():
    results = model.predict(frame)

# Mengecek apakah output berisi NaN (Not a Number)
torch.isnan(boxes_data).any()
```

**Kenapa `torch.no_grad()` penting?**
- Saat **training** model → PyTorch melacak semua operasi untuk menghitung gradient (backpropagation)
- Saat **inference** (hanya prediksi) → kita **tidak butuh gradient** → matikan saja → hemat memori & lebih cepat

---

### 4.3 Ultralytics YOLO

**Apa itu?** Library resmi untuk **YOLO** (You Only Look Once) — algoritma object detection tercepat di dunia.

**Referensi:** [docs.ultralytics.com](https://docs.ultralytics.com/)

**Fungsi yang dipakai:**

```python
# Load model dari file .pt
model = YOLO("best.pt")

# Jalankan deteksi (inference)
results = model.predict(
    source=frame,       # Gambar input
    imgsz=640,          # Resolusi inference
    conf=0.35,          # Confidence threshold
    verbose=False,      # Jangan print ke terminal
    max_det=20,         # Maksimal deteksi
)

# Ambil hasil
result = results[0]
boxes = result.boxes           # Bounding boxes
annotated = result.plot()      # Gambar frame dengan kotak deteksi

# Export ke format lain
model.export(format="openvino", dynamic=True, half=False)
```

---

### 4.4 NumPy (`np`)

**Apa itu?** Library untuk **komputasi numerik** — bekerja dengan array multidimensi secara efisien.

**Referensi:** [numpy.org](https://numpy.org/)

**Dalam kode ini dipakai untuk:**

```python
# Membuat gambar dummy untuk warmup (array 3D: height x width x 3 channel RGB)
dummy = np.random.randint(0, 255, (640, 640, 3), dtype=np.uint8)
```

**Penjelasan:**
- `np.random.randint(0, 255, ...)` → angka random 0-255 (range warna piksel)
- `(640, 640, 3)` → ukuran array: 640 tinggi × 640 lebar × 3 channel (R, G, B)
- `dtype=np.uint8` → tipe data: unsigned integer 8-bit (0-255)
- Hasilnya = gambar noise acak yang dipakai untuk "pemanasan" model

---

### 4.5 `deque` dari `collections`

**Apa itu?** **Double-ended queue** — seperti list, tapi bisa set ukuran maksimal (otomatis buang yang lama).

```python
from collections import deque

# List biasa — harus manual hapus elemen lama
timestamps = []
timestamps.append(time.time())
if len(timestamps) > 60:
    timestamps.pop(0)  # ❌ Lambat! O(n)

# Deque — otomatis buang elemen lama
timestamps = deque(maxlen=60)
timestamps.append(time.time())  # ✅ Otomatis! O(1)
```

**Kenapa dipakai?** Untuk menyimpan **60 timestamp terakhir** dan menghitung FPS rata-rata. Deque jauh lebih efisien daripada list biasa untuk operasi ini.

---

## 5. CONFIG Dictionary

*(Sudah dibahas di bagian 3.3 di atas)*

---

## 6. Class ThreadedVideoCapture (Baris 71-116)

### Konsep Python yang Perlu Dipahami:

#### 6.1 Class & OOP (Object-Oriented Programming)

```python
class ThreadedVideoCapture:
    def __init__(self, source=0, width=640, height=480, fps=30):
        self.cap = cv2.VideoCapture(source)
        self.frame = None
        self.stopped = False
```

**Konsep:**
- `class` → blueprint/cetakan untuk membuat objek
- `__init__` → **constructor** — fungsi yang dijalankan saat objek dibuat
- `self` → merujuk ke objek itu sendiri
- `self.cap` → **instance variable** — data milik objek ini

**Analogi:** Class itu seperti **resep kue**. Setiap kue yang dibuat dari resep itu adalah **objek (instance)**.

---

#### 6.2 Threading — Konsep Paling Penting!

**Masalah tanpa threading:**

```
Frame 1: [Capture 30ms] → [Inference 200ms] → [Display 5ms] = 235ms per frame
Frame 2: [Capture 30ms] → [Inference 200ms] → [Display 5ms] = 235ms per frame
Total: ~4 FPS 😢
```

**Dengan threading:**

```
Thread Webcam:  [Capture] [Capture] [Capture] [Capture] [Capture] ...
Thread Utama:   [Inference 200ms] → [Display] → [Inference 200ms] → [Display] ...
                ↑ Ambil frame terbaru dari thread webcam
Total: ~5 FPS 🎉 (dan latency lebih rendah!)
```

**Kode threading:**

```python
def start(self):
    # Buat thread baru yang menjalankan fungsi _update
    threading.Thread(
        target=self._update,  # Fungsi yang dijalankan di thread baru
        daemon=True           # Thread mati otomatis saat program utama selesai
    ).start()
    return self

def _update(self):
    """Loop tak terbatas di background — terus capture frame."""
    while not self.stopped:
        ret, frame = self.cap.read()
        with self.lock:       # 🔒 Lock agar thread-safe
            self.ret = ret
            self.frame = frame
```

**Konsep baru:**

| Konsep | Penjelasan |
|--------|-----------|
| `threading.Thread(...)` | Membuat thread baru (jalur eksekusi paralel) |
| `daemon=True` | Thread ini akan mati otomatis saat program utama selesai |
| `self.lock = threading.Lock()` | Mekanisme pengaman agar 2 thread tidak mengakses data yang sama secara bersamaan |
| `with self.lock:` | Kunci data saat mengakses → thread lain harus menunggu |

**Kenapa perlu Lock?**

Bayangkan thread webcam sedang **menulis** frame baru, dan thread utama sedang **membaca** frame yang sama secara bersamaan → data bisa **korup/rusak** (race condition). Lock mencegah ini.

```python
def read(self):
    with self.lock:  # 🔒 Tunggu sampai thread webcam selesai menulis
        return self.ret, self.frame.copy() if self.frame is not None else None
        #                     ↑ .copy() = buat salinan, bukan referensi
```

> [!WARNING]
> `.copy()` sangat penting di sini! Tanpa `.copy()`, thread utama dan thread webcam akan merujuk ke **objek yang sama** di memori → frame bisa berubah di tengah-tengah inference.

---

#### 6.3 `cv2.CAP_DSHOW` dan Properti Kamera

```python
self.cap = cv2.VideoCapture(source, cv2.CAP_DSHOW)
```

- `cv2.CAP_DSHOW` = **DirectShow** — API Windows untuk mengakses hardware kamera
- Tanpa ini, OpenCV mungkin menggunakan backend yang **lebih lambat** di Windows

```python
self.cap.set(cv2.CAP_PROP_BUFFERSIZE, 1)
```

- Buffer = antrian frame di dalam driver webcam
- Buffer = 1 artinya webcam hanya menyimpan **1 frame terbaru**
- **Dampak:** Mengurangi **latency** (tidak perlu membaca frame-frame lama yang menumpuk)

---

## 7. Class FPSCounter (Baris 122-141)

```python
class FPSCounter:
    def __init__(self, window_size=60):
        self.timestamps = deque(maxlen=window_size)
        self.inference_times = deque(maxlen=window_size)
```

### 7.1 Cara Menghitung FPS

**FPS = Frames Per Second** = berapa frame diproses per detik.

```python
@property
def fps(self):
    if len(self.timestamps) < 2:
        return 0.0
    elapsed = self.timestamps[-1] - self.timestamps[0]
    return (len(self.timestamps) - 1) / elapsed if elapsed > 0 else 0.0
```

**Penjelasan Matematika:**

```
Timestamp: [1.0, 1.2, 1.4, 1.6, 1.8]  (5 entri)
                                          
elapsed = 1.8 - 1.0 = 0.8 detik
frames  = 5 - 1 = 4 frame (jarak antar frame, bukan jumlah total)
FPS     = 4 / 0.8 = 5.0 FPS
```

Menggunakan **sliding window** (60 frame terakhir) agar FPS-nya **stabil**, tidak lompat-lompat.

### 7.2 `@property` — Python Decorator

```python
@property
def fps(self):
    ...
```

**Konsep:** `@property` membuat method bisa dipanggil **seperti atribut**:

```python
# Tanpa @property
fps_value = fps_counter.fps()    # Perlu tanda kurung ()

# Dengan @property
fps_value = fps_counter.fps      # Seperti mengakses variabel biasa ✨
```

**Dampak:** Kode lebih bersih dan intuitif.

---

## 8. Fungsi Load Model (Baris 147-236)

### 8.1 Strategi Fallback — Desain Pattern yang Pintar

```mermaid
flowchart TD
    A["load_model_with_fallback()"] --> B{"backend?"}
    B -->|pytorch| C["Load .pt langsung"]
    B -->|openvino| D["Coba load OpenVINO"]
    B -->|auto| D
    D --> E{"Model OpenVINO ada?"}
    E -->|Tidak| F["Auto-export dari .pt"]
    E -->|Ya| G["Load model OpenVINO"]
    F -->|Berhasil| G
    F -->|Gagal| H{"backend=auto?"}
    G --> I["Validasi: Test inference"]
    I --> J{"Output NaN?"}
    J -->|Tidak| K["✅ Pakai OpenVINO"]
    J -->|Ya| H
    H -->|Ya| C
    H -->|Tidak| L["❌ Exit program"]
```

**Kenapa ada fallback?**

> [!IMPORTANT]
> **OpenVINO** adalah library dari Intel untuk menjalankan AI model **lebih cepat** di hardware Intel.
> **Masalahnya:** Tidak semua model YOLO versi baru kompatibel sempurna dengan OpenVINO. Kadang hasilnya mengandung **NaN** (Not a Number) → kotak deteksi rusak/tidak valid.

Strategi fallback = **coba yang terbaik dulu, jika gagal → pakai yang pasti jalan**.

### 8.2 NaN Detection — Kenapa Penting?

```python
# NaN = Not a Number — hasil komputasi yang tidak valid
# Contoh: 0/0, inf - inf, sqrt(-1) → semua menghasilkan NaN

if torch.isnan(boxes_data).any():
    print("NaN terdeteksi!")
    return None, None
```

**Dampak tanpa NaN detection:**
- Bounding box bisa muncul di **koordinat gila** (contoh: x=999999, y=-inf)
- Program bisa **crash** saat mencoba menggambar kotak di posisi tidak valid
- Hasil deteksi **tidak bisa dipercaya**

### 8.3 `os.path.exists()` — Cek File Ada

```python
if not os.path.exists(pytorch_path):
    print(f"Model tidak ditemukan: {pytorch_path}")
    sys.exit(1)
```

**Konsep:** Selalu **cek dulu** sebelum membuka file. Ini disebut **defensive programming**.

### 8.4 `sys.exit(1)` — Keluar dengan Error Code

```python
sys.exit(1)  # Keluar program dengan kode error 1
sys.exit(0)  # Keluar program dengan kode sukses 0
```

- `0` = sukses
- `1` (atau angka lain) = error
- Berguna saat menjalankan program dari script lain yang perlu tahu apakah program berhasil atau gagal

---

## 9. Fungsi Warmup (Baris 242-258)

```python
def warmup_model(model, config, runs=3):
    dummy = np.random.randint(0, 255, (config["imgsz"], config["imgsz"], 3), dtype=np.uint8)
    for i in range(runs):
        model.predict(dummy, ...)
```

### Kenapa Harus Pemanasan?

**Analogi:** Seperti mobil di pagi hari yang dingin — mesin perlu dipanaskan dulu agar berjalan optimal.

**Alasan teknis:**
1. **Alokasi memori:** Inference pertama harus mengalokasikan memori untuk semua layer neural network
2. **JIT compilation:** PyTorch bisa mengoptimasi operasi pada saat pertama kali dijalankan
3. **Cache CPU:** Data model perlu dimuat ke cache CPU (L1/L2/L3)

**Dampaknya:**

```
Tanpa warmup:
  Frame 1: 800ms ← sangat lambat!
  Frame 2: 300ms
  Frame 3: 250ms
  ...

Dengan warmup (3 runs):
  Warmup 1: 800ms (kita tidak peduli)
  Warmup 2: 300ms (kita tidak peduli)
  Warmup 3: 250ms (kita tidak peduli)
  Frame 1: 250ms ← langsung cepat!
  Frame 2: 240ms
  ...
```

### `flush=True` dan `end=" "`

```python
print(f"  Warming up...", end=" ", flush=True)
```

- `end=" "` → jangan ganti baris (default `end="\n"`)
- `flush=True` → cetak langsung ke terminal, jangan tunggu buffer penuh

**Dampak:** Output muncul **real-time** saat warmup berjalan, bukan sekaligus setelah selesai.

---

## 10. Fungsi Draw Overlay (Baris 264-287)

```python
def draw_info_overlay(frame, fps_counter, frame_count, backend_name, detections=0):
```

### 10.1 Gambar Background Semi-Transparan

```python
overlay = frame.copy()                                    # 1. Salin frame
cv2.rectangle(overlay, (10, 10), (340, 140), (0,0,0), -1) # 2. Gambar kotak hitam di salinan
cv2.addWeighted(overlay, 0.6, frame, 0.4, 0, frame)       # 3. Campurkan: 60% hitam + 40% asli
```

**Penjelasan `addWeighted`:**
```
Piksel hasil = (0.6 × piksel overlay) + (0.4 × piksel frame) + 0
```

Ini membuat efek **semi-transparan** — teks terlihat jelas di atas background gelap, tapi kita masih bisa melihat video di belakangnya.

### 10.2 Warna dalam OpenCV — Format BGR

```python
fps_color = (0, 255, 100)   # Format: (Blue, Green, Red)
```

> [!WARNING]
> OpenCV menggunakan **BGR** (Blue-Green-Red), bukan RGB seperti kebanyakan library lain! 
> - `(0, 255, 100)` = hijau cerah
> - `(0, 0, 255)` = merah
> - `(255, 255, 0)` = cyan

### 10.3 `cv2.putText` — Menulis Teks

```python
cv2.putText(
    frame,                     # Gambar target
    f"FPS: {fps:.1f}",        # Teks yang ditulis
    (20, 38),                  # Posisi (x, y) — dari kiri atas
    cv2.FONT_HERSHEY_SIMPLEX, # Font
    0.7,                       # Ukuran font
    fps_color,                 # Warna (BGR)
    2                          # Ketebalan garis
)
```

### 10.4 Warna FPS Adaptif

```python
fps_color = (0, 255, 100) if fps >= 15 else (0, 255, 255) if fps >= 8 else (0, 0, 255)
```

Ini adalah **ternary operator** bertingkat:

| Kondisi | Warna | Arti |
|---------|-------|------|
| FPS ≥ 15 | 🟢 Hijau | Bagus! Real-time smooth |
| 8 ≤ FPS < 15 | 🟡 Kuning | Oke, masih bisa jalan |
| FPS < 8 | 🔴 Merah | Lambat! Perlu optimasi |

---

## 11. Main Loop — Jantung Program (Baris 304-473)

### 11.1 `argparse` — Command Line Arguments

```python
parser = argparse.ArgumentParser(description="Fire & Smoke Detection")
parser.add_argument("--conf", type=float, default=None)
parser.add_argument("--backend", type=str, choices=["auto", "openvino", "pytorch"])
args = parser.parse_args()
```

**Artinya:** Kamu bisa menjalankan program dengan parameter:

```bash
python webcamLaptop.py --conf 0.5 --backend pytorch --imgsz 480
```

Tanpa argparse, kamu harus **edit kode** setiap kali ingin mengubah pengaturan.

### 11.2 `torch.set_num_threads(8)` — Optimasi CPU

```python
torch.set_num_threads(CONFIG["num_threads"])
```

**Kenapa 8?** Karena Intel i5-1135G7 punya:
- 4 core fisik
- 8 thread logis (Hyper-Threading)

Memberitahu PyTorch untuk menggunakan **semua thread** yang tersedia.

### 11.3 `with torch.no_grad():` — Context Manager

```python
with torch.no_grad():
    while True:
        results = model.predict(frame)
```

**Konsep Python — Context Manager:**
- `with` memastikan sesuatu **dimulai** dan **diakhiri** dengan benar
- `torch.no_grad()` mematikan gradient tracking selama berada di dalam blok `with`
- Saat keluar dari blok `with` → gradient tracking otomatis kembali normal

**Dampak:** ~10-20% hemat memori dan sedikit lebih cepat.

### 11.4 Inference Loop

```python
# Ukur waktu inference
t0 = time.perf_counter()              # ⏱️ Mulai stopwatch
results = model.predict(source=frame)  # 🧠 AI mendeteksi objek
t1 = time.perf_counter()              # ⏱️ Stop stopwatch
inference_ms = (t1 - t0) * 1000       # Konversi detik → milidetik
```

**`time.perf_counter()`** vs **`time.time()`:**
- `perf_counter()` → presisi tinggi (**nanosecond**), cocok untuk mengukur durasi kode
- `time()` → presisi rendah, cocok untuk jam/tanggal

### 11.5 Filter NaN Boxes

```python
if result.boxes is not None and len(result.boxes) > 0:
    boxes_data = result.boxes.data
    valid_mask = ~torch.isnan(boxes_data).any(dim=1)
    if valid_mask.sum() < len(boxes_data):
        result.boxes = result.boxes[valid_mask]
```

**Penjelasan baris per baris:**

```python
boxes_data = result.boxes.data
# Tensor berisi data semua bounding box
# Format: [[x1, y1, x2, y2, confidence, class_id], ...]

valid_mask = ~torch.isnan(boxes_data).any(dim=1)
# torch.isnan(boxes_data)     → True/False per elemen (apakah NaN?)
# .any(dim=1)                 → Apakah ada NaN di setiap BARIS?
# ~                           → Negasi (flip True↔False)
# Hasil: [True, True, False, True] → baris 3 punya NaN

result.boxes = result.boxes[valid_mask]
# Filter: ambil hanya baris yang valid (tidak ada NaN)
```

### 11.6 `cv2.waitKey(1) & 0xFF`

```python
key = cv2.waitKey(1) & 0xFF
if key == ord('q') or key == ord('Q'):
    break
```

**Penjelasan:**
- `cv2.waitKey(1)` → tunggu 1 milidetik untuk input keyboard
- `& 0xFF` → ambil 8 bit terakhir (untuk kompatibilitas cross-platform)
- `ord('q')` → konversi karakter 'q' ke kode ASCII (113)

### 11.7 `try...except...finally` — Error Handling

```python
try:
    # Kode utama — bisa error kapan saja
    while True:
        ...
except KeyboardInterrupt:
    # Ctrl+C ditekan
    print("Dihentikan.")
finally:
    # SELALU dijalankan, error atau tidak
    cap.release()            # Lepas webcam
    cv2.destroyAllWindows()  # Tutup semua window
```

**Kenapa penting?**
- Tanpa `finally` → jika program crash, webcam **tetap terkunci** dan window tidak tertutup
- `finally` menjamin **cleanup selalu berjalan**, tidak peduli apakah program selesai normal atau error

### 11.8 `if __name__ == "__main__":` — Entry Point

```python
if __name__ == "__main__":
    main()
```

**Konsep Python yang SANGAT penting:**
- Setiap file Python punya variabel `__name__`
- Jika file **dijalankan langsung** → `__name__ == "__main__"` (True)
- Jika file **di-import** oleh file lain → `__name__ == "nama_file"` (False)

**Contoh:**
```bash
# Jika kamu jalankan: python webcamLaptop.py
# → __name__ = "__main__" → main() dijalankan ✅

# Jika di file lain: import webcamLaptop
# → __name__ = "webcamLaptop" → main() TIDAK dijalankan ✅
```

---

## 12. Referensi & Sumber Belajar

### 📚 Library & Dokumentasi Resmi

| Library | Dokumentasi | Apa yang Dipelajari |
|---------|-------------|---------------------|
| **Python** | [docs.python.org](https://docs.python.org/3/) | Dasar bahasa Python |
| **OpenCV** | [docs.opencv.org](https://docs.opencv.org/) | Computer vision, akses webcam |
| **PyTorch** | [pytorch.org/docs](https://pytorch.org/docs/) | Deep learning framework |
| **Ultralytics YOLO** | [docs.ultralytics.com](https://docs.ultralytics.com/) | Object detection dengan YOLO |
| **NumPy** | [numpy.org/doc](https://numpy.org/doc/) | Array & komputasi numerik |
| **OpenVINO** | [docs.openvino.ai](https://docs.openvino.ai/) | Optimasi inference di Intel |

### 🎓 Konsep Python yang Dipakai

| Konsep | Level | Baris di Kode |
|--------|-------|---------------|
| Import & module | Dasar | 24-33 |
| Dictionary | Dasar | 39-65 |
| f-string | Dasar | 87, 184, dll |
| `if __name__` | Dasar | 476-477 |
| for loop | Dasar | 255-257 |
| try/except/finally | Menengah | 408-472 |
| Class & OOP | Menengah | 71-141 |
| `@property` decorator | Menengah | 132-141 |
| Context manager (`with`) | Menengah | 102, 107, 409 |
| Threading | Lanjutan | 95-104 |
| Lock (thread safety) | Lanjutan | 92, 102-104, 107-108 |
| Ternary operator bertingkat | Menengah | 276 |
| Bitwise AND (`& 0xFF`) | Lanjutan | 451 |
| Boolean indexing (tensor) | Lanjutan | 429-431 |

### 🎯 Urutan Belajar yang Disarankan

```mermaid
flowchart LR
    A["1️⃣ Python Dasar<br/>variable, loop, function<br/>dict, list, string"] --> B["2️⃣ OOP<br/>class, __init__<br/>self, method"]
    B --> C["3️⃣ NumPy<br/>array, shape<br/>dtype, random"]
    C --> D["4️⃣ OpenCV<br/>VideoCapture<br/>imshow, putText"]
    D --> E["5️⃣ Threading<br/>Thread, Lock<br/>daemon"]
    E --> F["6️⃣ PyTorch<br/>tensor, no_grad<br/>model loading"]
    F --> G["7️⃣ YOLO<br/>predict, export<br/>object detection"]
```

### 💡 Tips Belajar

> [!TIP]
> 1. **Jangan hafalkan** — pahami **kenapa** kode itu ditulis, bukan hanya **apa** yang ditulis
> 2. **Eksperimen** — ubah nilai CONFIG dan lihat apa yang berubah
> 3. **Baca error** — pesan error Python biasanya sangat informatif
> 4. **Print semuanya** — tambahkan `print()` untuk melihat nilai variabel saat runtime
> 5. **Satu konsep per hari** — jangan terburu-buru, pahami satu hal sampai benar-benar paham

---

## 📝 Ringkasan: Kenapa Setiap Bagian Kode Ada?

| Bagian Kode | Kenapa Ada? | Apa yang Terjadi Tanpanya? |
|------------|-------------|---------------------------|
| **CONFIG dict** | Centralisasi semua pengaturan | Harus edit kode di banyak tempat |
| **ThreadedVideoCapture** | Capture & inference berjalan paralel | FPS lebih rendah, latency tinggi |
| **FPSCounter** | Monitor performa real-time | Tidak tahu seberapa cepat/lambat sistem |
| **Fallback mechanism** | Otomatis pilih backend terbaik | Harus coba manual satu per satu |
| **NaN filter** | Buang hasil deteksi yang rusak | Program crash atau tampilan error |
| **Warmup** | Frame pertama langsung cepat | Frame 1-3 sangat lambat |
| **Semi-transparent overlay** | Info FPS terbaca jelas | Teks tertumpuk dengan video |
| **argparse** | Ubah setting tanpa edit kode | Harus edit file setiap kali |
| **try/finally** | Webcam & window selalu ditutup | Webcam terkunci setelah crash |
| **Screenshot (S key)** | Simpan hasil deteksi | Harus pakai screen capture terpisah |

---

> [!NOTE]
> Jika ada bagian yang masih belum kamu pahami, tanyakan saja! Kita bisa bahas lebih detail per bagian. Belajar coding itu proses — tidak harus langsung paham semua sekaligus. 💪
