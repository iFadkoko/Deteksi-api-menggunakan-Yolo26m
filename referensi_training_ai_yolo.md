# 📚 Referensi Lengkap: Training AI Object Detection (YOLO)
## Berdasarkan Notebook: `smoke-fire-detection-yolo-v12.ipynb`
### Oleh: Mina Nabil Samir (Sumber Referensi)

---

## 🎯 Tujuan Dokumen Ini

Dokumen ini adalah **panduan belajar** yang menjelaskan **setiap langkah** dalam proses training AI untuk mendeteksi objek (asap & api) menggunakan YOLO. Semua penjelasan berdasarkan notebook referensi yang sudah **berhasil** melakukan training.

Dengan memahami dokumen ini, kamu akan paham:
1. **Mengapa** setiap langkah diperlukan
2. **Apa** yang dilakukan setiap baris kode
3. **Bagaimana** mengadaptasinya ke project kamu sendiri

---

## 🗺️ Gambaran Besar: Alur Training AI

Sebelum masuk ke detail, pahami dulu **alur besar** training AI object detection:

```mermaid
flowchart TD
    A["📦 TAHAP 1\nSiapkan Dataset"] --> B["🧹 TAHAP 2\nBersihkan Data"]
    B --> C["📋 TAHAP 3\nBuat Config (data.yaml)"]
    C --> D["👁️ TAHAP 4\nVisualisasi & Verifikasi Data"]
    D --> E["🧠 TAHAP 5\nTraining Model"]
    E --> F["📊 TAHAP 6\nEvaluasi Model"]
    F --> G["🚀 TAHAP 7\nGunakan Model"]
    
    style A fill:#2d3436,stroke:#00b894,color:#fff
    style B fill:#2d3436,stroke:#e17055,color:#fff
    style C fill:#2d3436,stroke:#0984e3,color:#fff
    style D fill:#2d3436,stroke:#6c5ce7,color:#fff
    style E fill:#2d3436,stroke:#fdcb6e,color:#fff
    style F fill:#2d3436,stroke:#00cec9,color:#fff
    style G fill:#2d3436,stroke:#e84393,color:#fff
```

> [!IMPORTANT]
> **Prinsip utama**: Kualitas AI ditentukan oleh **kualitas data**, bukan hanya oleh model. Data yang buruk = AI yang buruk, tidak peduli secanggih apapun modelnya.

---

## 📦 TAHAP 1: Import Library & Setup Environment

### Kode dari Notebook:
```python
import csv
import shutil
import os
import cv2
import numpy as np
```

### 🧑‍🏫 Penjelasan untuk Setiap Library:

| Library | Fungsi | Mengapa Penting? |
|---------|--------|-----------------|
| `csv` | Membaca/menulis file CSV | Untuk membuat **laporan** data cleaning. Kamu perlu tahu gambar mana yang bermasalah |
| `shutil` | Operasi file tingkat tinggi (copy, move, delete) | Untuk **memindahkan** gambar baik/buruk ke folder berbeda |
| `os` | Interaksi dengan sistem operasi (path, folder) | Untuk **navigasi** folder dataset, membuat folder baru |
| `cv2` (OpenCV) | Computer Vision — baca, proses, tampilkan gambar | Untuk **memvalidasi** apakah gambar bisa dibaca dengan benar |
| `numpy` | Komputasi numerik, array multidimensi | Gambar di komputer = **array angka**. NumPy adalah fondasi untuk itu |

> [!NOTE]
> **Pelajaran**: Sebelum mulai training, kamu harus punya tools untuk **mengelola data**. Jangan langsung loncat ke training!

---

## 🧹 TAHAP 2: Data Cleaning (Membersihkan Dataset)

Ini adalah **tahap terpenting** yang sering dilewati pemula. Notebook referensi menghabiskan **3 cell penuh** untuk ini!

### 2a. Definisi Path (Lokasi Folder)

```python
ROOT = "/kaggle/input/smoke-fire-detection-yolo/data"
BAD_IMAGES_DIR = "/kaggle/working/bad_images"
BAD_LABELS_DIR = "/kaggle/working/bad_labels"
CLEAN_ROOT = "/kaggle/working/clean_data"
REPORT_CSV = "/kaggle/working/data_clean_report.csv"
```

### 🧑‍🏫 Penjelasan:

| Variable | Isi | Tujuan |
|----------|-----|--------|
| `ROOT` | Lokasi dataset asli | Sumber data mentah dari Kaggle |
| `BAD_IMAGES_DIR` | Folder untuk gambar bermasalah | **Isolasi** gambar buruk, jangan hapus! Simpan untuk analisis |
| `BAD_LABELS_DIR` | Folder untuk label bermasalah | Label yang sesuai gambar buruk juga harus dipisahkan |
| `CLEAN_ROOT` | Folder data bersih | Ini yang akan **digunakan untuk training** |
| `REPORT_CSV` | File laporan CSV | Dokumentasi: gambar mana yang dibuang dan mengapa |

> [!TIP]
> **Best Practice**: Jangan pernah **menghapus** data mentah! Selalu **copy** yang bersih ke folder baru. Jika ada kesalahan, kamu masih punya data asli.

### 2b. Daftar Gambar Bermasalah (Manual Inspection)

```python
bad_list = [
    "/kaggle/input/.../PublicDataset01005.jpg",
    "/kaggle/input/.../PublicDataset00864.jpg",
    # ... 22 gambar total
]
```

### 🧑‍🏫 Mengapa ada daftar "bad_list"?

Ini artinya author **sudah memeriksa dataset secara manual** dan menemukan 22 gambar yang bermasalah. Ini bisa berupa:
- Gambar yang **salah label** (misal: gambar normal tapi dilabeli "fire")
- Gambar yang **ambigu** (tidak jelas apakah itu asap atau kabut)
- Gambar yang **tidak relevan** (bukan tentang asap/api sama sekali)

> [!IMPORTANT]
> **Ini menunjukkan dedikasi**. Author tidak hanya download dataset dan langsung training. Dia **memeriksa satu per satu** dan menemukan 22 gambar yang harus dibuang dari ~21,000+ gambar. Ini adalah tanda profesionalisme dalam Data Science.

### 2c. Proses Cleaning Utama

```python
# Buat folder-folder yang dibutuhkan
os.makedirs(BAD_IMAGES_DIR, exist_ok=True)
os.makedirs(BAD_LABELS_DIR, exist_ok=True)
for split in ["train", "val", "test"]:
    os.makedirs(os.path.join(CLEAN_ROOT, split, "images"), exist_ok=True)
    os.makedirs(os.path.join(CLEAN_ROOT, split, "labels"), exist_ok=True)
```

### 🧑‍🏫 Penjelasan Struktur Folder:

```
clean_data/
├── train/          ← Data untuk BELAJAR (70-80% data)
│   ├── images/     ← Gambar-gambar training
│   └── labels/     ← Label/anotasi untuk setiap gambar
├── val/            ← Data untuk VALIDASI (10-15% data)
│   ├── images/
│   └── labels/
└── test/           ← Data untuk TES AKHIR (10-15% data)
    ├── images/
    └── labels/
```

> [!IMPORTANT]
> **Mengapa dibagi 3 (train/val/test)?**
> 
> Bayangkan kamu belajar untuk ujian:
> - **Train** = Buku pelajaran yang kamu baca dan pelajari
> - **Val** = Latihan soal yang kamu kerjakan untuk cek pemahaman (boleh lihat jawaban)
> - **Test** = Ujian akhir yang **belum pernah** kamu lihat (untuk mengukur kemampuan sebenarnya)
> 
> Jika kamu pakai soal ujian untuk belajar, kamu hanya **menghafal**, bukan **memahami**. Sama dengan AI — jika AI ditraining dengan data test, hasilnya akan terlihat bagus tapi **tidak berguna di dunia nyata**. Ini disebut **overfitting**.

### Fungsi Validasi Gambar:

```python
def is_valid_image(image_path):
    try:
        img = cv2.imread(image_path)
        if img is None:       # Gambar gagal dibaca
            return False
        if img.size == 0:      # Gambar kosong (0 pixel)
            return False
        return True
    except Exception as e:
        print(f" Error in Image Read {image_path}: {e}")
        return False
```

### 🧑‍🏫 Mengapa perlu validasi gambar?

Dataset besar sering mengandung:
- File **corrupt** (rusak saat download)
- File **berukuran 0 bytes** (kosong)
- File dengan **format salah** (bukan gambar tapi berekstensi .jpg)

Jika gambar-gambar ini masuk ke proses training, AI akan **crash** atau belajar dari "sampah". Fungsi ini memastikan setiap gambar **benar-benar bisa dibaca** oleh OpenCV.

### Logika Cleaning Utama (disederhanakan):

```python
for split in ["train", "val", "test"]:
    for fname in sorted(os.listdir(src_img_dir)):
        # FILTER 1: Apakah ada di daftar "bad_list"?
        if src_img in bad_list:
            → Pindahkan ke BAD_IMAGES_DIR
            → Catat di laporan
            → SKIP (jangan copy ke clean_data)
        
        # FILTER 2: Apakah gambar bisa dibaca?
        if not is_valid_image(src_img):
            → Pindahkan ke BAD_IMAGES_DIR
            → Catat di laporan
            → SKIP
        
        # LOLOS KEDUA FILTER: Copy ke clean_data
        → Copy gambar ke dst_img_dir
        → Copy label ke dst_lbl_dir (jika ada)
        → Catat di laporan
```

### Hasil Output:
```
==================================================
train: 14107 Valid Images 
val:   3096  Valid Images 
test:  4302  Valid Images
```

> [!TIP]
> **Total: ~21,505 gambar bersih** dari dataset asli. Ini jumlah yang sangat baik untuk training object detection!

---

## 📋 TAHAP 3: Buat File Konfigurasi (`data.yaml`)

```python
yaml_text = f"""train: {CLEAN_ROOT}/train/images
val: {CLEAN_ROOT}/val/images
test: {CLEAN_ROOT}/test/images

nc: 2
names: ['smoke','fire']
"""
with open("/kaggle/working/data.yaml", "w", encoding="utf-8") as yf:
    yf.write(yaml_text)
```

### 🧑‍🏫 Apa itu `data.yaml` dan Mengapa SANGAT Penting?

`data.yaml` adalah **"peta" untuk YOLO**. Tanpa file ini, YOLO tidak tahu:
- **Di mana** mencari gambar training/validation/test
- **Berapa** jenis objek yang harus dideteksi
- **Apa nama** setiap jenis objek

### Penjelasan Setiap Baris:

```yaml
train: /path/to/train/images    # Lokasi gambar training
val: /path/to/val/images        # Lokasi gambar validation
test: /path/to/test/images      # Lokasi gambar test

nc: 2                           # Number of Classes (jumlah kelas)
names: ['smoke', 'fire']        # Nama setiap kelas (urutan = index)
```

> [!WARNING]
> **Perbandingan dengan project kamu** ([dataset.yaml](file:///e:/CODING/BELAJAR%20PYTHON/dataset.yaml)):
> 
> | | Notebook Referensi | Project Kamu |
> |---|---|---|
> | Jumlah kelas (`nc`) | **2** (smoke, fire) | **4** (fire, light, nonfire, smoke) |
> | Kelas | smoke (0), fire (1) | fire (0), light (1), nonfire (2), smoke (3) |
> 
> Project kamu lebih kompleks karena punya **4 kelas**. Ini berarti kamu perlu **lebih banyak data** per kelas agar AI bisa belajar membedakan keempatnya dengan baik.

### Apa itu "Label" dalam Dataset YOLO?

Setiap gambar punya file `.txt` dengan format:

```
<class_id> <x_center> <y_center> <width> <height>
```

Contoh:
```
0 0.45 0.30 0.20 0.15
1 0.70 0.65 0.30 0.25
```

Artinya:
- Baris 1: Ada **smoke** (class 0) di posisi (45%, 30%) dengan ukuran 20% x 15% dari gambar
- Baris 2: Ada **fire** (class 1) di posisi (70%, 65%) dengan ukuran 30% x 25% dari gambar

> [!NOTE]
> Semua koordinat dalam format **normalized** (0.0 - 1.0), bukan pixel. Ini agar label tetap valid walaupun gambar di-resize!

---

## 👁️ TAHAP 4: Visualisasi Data

```python
def plot_image_with_boxes(img_path, label_path):
    img = cv2.imread(img_path)
    h, w, _ = img.shape
    label_file = label_path.replace('.jpg', '.txt').replace('.png', '.txt')
    if os.path.exists(label_file):
        with open(label_file, "r") as f:
            for line in f.readlines():
                cls, x_center, y_center, bw, bh = map(float, line.strip().split())
                # Konversi dari normalized ke pixel
                x1 = int((x_center - bw/2) * w)
                y1 = int((y_center - bh/2) * h)
                x2 = int((x_center + bw/2) * w)
                y2 = int((y_center + bh/2) * h)
                # Warna berbeda per kelas
                color = (0, 255, 0) if cls == 0 else (0, 0, 255)
                cv2.rectangle(img, (x1, y1), (x2, y2), color, 2)
                cls_name = "smoke" if cls == 0 else "fire"
                cv2.putText(img, cls_name, (x1, y1 - 5), ...)
    img = cv2.cvtColor(img, cv2.COLOR_BGR2RGB)
    return img
```

### 🧑‍🏫 Mengapa Visualisasi WAJIB Dilakukan?

1. **Verifikasi label benar** — Apakah bounding box benar-benar mengelilingi objek yang tepat?
2. **Cek kualitas data** — Apakah ada label yang salah posisi?
3. **Pahami distribusi** — Apakah smoke dan fire seimbang jumlahnya?

### Penjelasan Konversi Koordinat:

```
Format YOLO (normalized):       Format Pixel:
x_center = 0.45                 x1 = (0.45 - 0.20/2) × width  = left edge
y_center = 0.30                 y1 = (0.30 - 0.15/2) × height = top edge  
bw = 0.20                       x2 = (0.45 + 0.20/2) × width  = right edge
bh = 0.15                       y2 = (0.30 + 0.15/2) × height = bottom edge
```

```mermaid
graph LR
    A["YOLO Format\n(center_x, center_y, w, h)\nNormalized 0-1"] -->|"Konversi"| B["Pixel Format\n(x1, y1, x2, y2)\nKoordinat sudut"]
    
    style A fill:#2d3436,stroke:#0984e3,color:#fff
    style B fill:#2d3436,stroke:#00b894,color:#fff
```

> [!TIP]
> **Selalu visualisasi data sebelum training!** Ini bisa menghemat berjam-jam waktu training yang sia-sia karena data bermasalah.

---

## 🧠 TAHAP 5: Training Model (Inti dari Semuanya!)

### 5a. Install Ultralytics
```python
!pip install ultralytics
```
**Ultralytics** adalah library Python yang menyediakan YOLO siap pakai. Tanpa library ini, kamu harus menulis ribuan baris kode neural network dari nol!

### 5b. Import dan Load Model
```python
from ultralytics import YOLO

model = YOLO("yolo12n.pt")
```

### 🧑‍🏫 Apa yang terjadi di sini?

1. `YOLO("yolo12n.pt")` — Memuat model YOLO versi 12, varian **nano** (terkecil)
2. `.pt` = file **PyTorch** yang berisi **weights** (pengetahuan) yang sudah dilatih sebelumnya

### Apa itu "Pretrained Weights"?

Bayangkan kamu mau belajar mengenali api. Kamu punya dua pilihan:
- **Dari nol**: Belajar apa itu warna, bentuk, garis, tepi, baru kemudian belajar api → **LAMA!**
- **Transfer Learning**: Sudah tahu warna, bentuk, garis, tepi (dari pengalaman hidup), tinggal belajar **spesifik tentang api** → **CEPAT!**

`yolo12n.pt` sudah ditraining dengan **jutaan gambar umum** (COCO dataset). Dia sudah "tahu" konsep dasar visual. Kita hanya perlu **mengajari ulang** untuk mengenali smoke & fire secara spesifik. Ini disebut **Transfer Learning** atau **Fine-tuning**.

### Varian YOLO berdasarkan ukuran:

| Model | Ukuran | Kecepatan | Akurasi | Cocok untuk |
|-------|--------|-----------|---------|-------------|
| `yolo12n` (nano) | ~6 MB | ⚡⚡⚡⚡⚡ | ⭐⭐ | Edge device, mobile |
| `yolo12s` (small) | ~20 MB | ⚡⚡⚡⚡ | ⭐⭐⭐ | Real-time |
| `yolo12m` (medium) | ~50 MB | ⚡⚡⚡ | ⭐⭐⭐⭐ | **Keseimbangan terbaik** |
| `yolo12l` (large) | ~80 MB | ⚡⚡ | ⭐⭐⭐⭐⭐ | Server |
| `yolo12x` (extra-large) | ~130 MB | ⚡ | ⭐⭐⭐⭐⭐ | Research, kompetisi |

> [!WARNING]
> **Perbandingan dengan project kamu** ([RunTraining.py](file:///e:/CODING/BELAJAR%20PYTHON/RunTraining.py)):
> 
> | | Notebook Referensi | Project Kamu |
> |---|---|---|
> | Model | `yolo12n.pt` (nano) | `yolov26m.pt` (medium, versi lebih baru) |
> 
> Kamu memilih model **medium** yang lebih besar. Ini bagus untuk akurasi, tapi butuh **lebih banyak VRAM GPU** dan waktu training lebih lama.

### 5c. Mulai Training!

```python
results = model.train(
    data="/kaggle/working/data.yaml",
    epochs=60,
    imgsz=640,
    verbose=True
)
```

### 🧑‍🏫 Penjelasan Setiap Parameter:

| Parameter | Nilai | Penjelasan |
|-----------|-------|------------|
| `data` | `"data.yaml"` | Lokasi file konfigurasi dataset |
| `epochs` | `60` | Berapa kali AI akan **melihat seluruh dataset** |
| `imgsz` | `640` | Resolusi gambar saat training (640×640 pixel) |
| `verbose` | `True` | Tampilkan progress detail saat training |

### Apa itu "Epoch"?

Satu **epoch** = AI melihat **SEMUA** gambar training **satu kali**.

Bayangkan kamu membaca buku pelajaran:
- Epoch 1: Baca buku dari awal sampai akhir → pemahaman masih rendah
- Epoch 10: Baca ulang ke-10 → mulai memahami pola
- Epoch 30: Baca ulang ke-30 → sudah cukup paham
- Epoch 60: Baca ulang ke-60 → sangat paham (tapi hati-hati **menghafal**!)

> [!CAUTION]
> **Terlalu banyak epoch bisa berbahaya!** Jika AI "membaca" terlalu banyak kali, dia mulai **menghafal** gambar training (overfitting) daripada **memahami** konsep umum. Akurasi di training naik, tapi di dunia nyata turun!

### Perbandingan Parameter Training:

| | Notebook Referensi | Project Kamu |
|---|---|---|
| `epochs` | **60** | **10** |
| `batch` | default (16) | **16** |
| `imgsz` | **640** | **640** |
| `device` | default (auto) | **0** (GPU pertama) |
| `name` | default | `yolov26m_FireAndSmoke` |

> [!NOTE]
> **Tentang epochs**: Referensi menggunakan 60 epoch, kamu hanya 10. Untuk awal-awal belajar, 10 epoch cukup untuk **mencoba apakah pipeline bekerja**. Setelah yakin semuanya berjalan, naikkan ke 50-100 epoch untuk hasil lebih baik.
>
> **Tentang `device=0`**: Di [RunTraining.py](file:///e:/CODING/BELAJAR%20PYTHON/RunTraining.py) kamu menggunakan `device=0`, yang berarti **paksa gunakan GPU**. Ini bagus! Tapi pastikan CUDA sudah aktif (inilah mengapa kita tadi fix masalah CUDA).

### Apa itu `batch`?

**Batch size** = berapa gambar yang diproses **sekaligus** dalam satu langkah.

| Batch Size | Pro | Kontra |
|-----------|-----|--------|
| Kecil (4-8) | Hemat VRAM | Training lebih lambat, kurang stabil |
| Medium (16) | **Keseimbangan terbaik** | — |
| Besar (32-64) | Training lebih cepat, lebih stabil | Butuh banyak VRAM |

> [!TIP]
> Dengan RTX 2060 SUPER (8GB VRAM) milikmu, `batch=16` dengan `imgsz=640` adalah pilihan yang **tepat** untuk model medium!

### Apa itu `imgsz`?

Semua gambar akan di-**resize** ke ukuran ini sebelum diproses AI:
- **640** = standar YOLO, keseimbangan kecepatan & akurasi
- **320** = lebih cepat tapi kurang detail
- **1280** = lebih akurat tapi **sangat lambat** dan butuh banyak VRAM

---

## 📊 TAHAP 6: Evaluasi Model

```python
model.val()
```

### 🧑‍🏫 Apa yang dilakukan `model.val()`?

Setelah training selesai, kita perlu **mengukur** seberapa bagus AI yang sudah dilatih. `model.val()` menjalankan model pada **data validation** dan menghitung metrik berikut:

### Metrik Evaluasi Utama:

| Metrik | Arti | Analogi |
|--------|------|---------|
| **Precision** | Dari semua yang AI bilang "api", berapa yang **benar** api? | Dari semua orang yang kamu tuduh mencuri, berapa yang benar-benar pencuri? |
| **Recall** | Dari semua api yang **ada**, berapa yang **berhasil ditemukan** AI? | Dari semua pencuri yang ada, berapa yang berhasil kamu tangkap? |
| **mAP50** | Mean Average Precision pada IoU 50% | Skor keseluruhan (semakin tinggi semakin bagus) |
| **mAP50-95** | mAP pada berbagai threshold IoU | Skor yang lebih **ketat** dan realistis |

### Apa itu IoU (Intersection over Union)?

```
IoU = Area Overlap / Area Gabungan

IoU = 1.0 → Prediksi sempurna (box prediksi = box sebenarnya)
IoU = 0.5 → Overlap 50% (masih dianggap "benar" di mAP50)
IoU = 0.0 → Tidak overlap sama sekali (salah total)
```

> [!TIP]
> Untuk aplikasi **keamanan** (deteksi api/asap), **Recall** lebih penting daripada Precision. Lebih baik AI memberi **false alarm** (salah deteksi) daripada **melewatkan api** yang sebenarnya ada!

---

## 🔄 Perbandingan: Notebook Referensi vs Project Kamu

| Aspek | Notebook Referensi | Project Kamu |
|-------|-------------------|-------------|
| **Platform** | Kaggle Notebook | Lokal (Windows + RTX 2060S) |
| **Python** | 3.11 | 3.14 (perlu downgrade ke 3.12/3.13) |
| **Model** | YOLOv12 nano | YOLOv26 medium |
| **Dataset** | ~21,505 gambar, 2 kelas | Custom dataset, 4 kelas |
| **Data Cleaning** | ✅ Ya (sangat teliti) | ❓ Belum terlihat |
| **Visualisasi** | ✅ Ya | ❓ Belum terlihat |
| **Epochs** | 60 | 10 |
| **GPU** | Kaggle GPU (gratis) | RTX 2060 SUPER 8GB |

---

## 📝 Kesimpulan & Saran untuk Project Kamu

### Yang SUDAH BAGUS di project kamu:
1. ✅ Struktur folder dataset sudah benar (train/val/test)
2. ✅ File `dataset.yaml` sudah ada dan formatnya benar
3. ✅ Pilihan model (YOLOv26 medium) bagus untuk akurasi
4. ✅ Parameter training masuk akal untuk GPU kamu

### Yang PERLU DITAMBAHKAN:

> [!IMPORTANT]
> **Rekomendasi berdasarkan pelajaran dari notebook referensi:**
> 
> 1. **Data Cleaning** — Buat script untuk memvalidasi semua gambar di dataset kamu. Gambar corrupt bisa membuat training gagal!
> 
> 2. **Visualisasi Data** — Sebelum training, tampilkan beberapa gambar dengan bounding box untuk memastikan label sudah benar
> 
> 3. **Naikkan Epochs** — Setelah pipeline berjalan, coba naikkan ke 50-100 epoch untuk hasil lebih baik
> 
> 4. **Fix CUDA** — Pastikan PyTorch CUDA berjalan (yang sedang kita kerjakan sekarang!)
> 
> 5. **Simpan Hasil** — Setelah training, model terbaik ada di `runs/detect/yolov26m_FireAndSmoke/weights/best.pt`

### Urutan yang Disarankan:

```mermaid
flowchart TD
    A["1. Fix CUDA ✅\n(sudah dikerjakan)"] --> B["2. Buat script\nvalidasi gambar"]
    B --> C["3. Jalankan validasi\npada dataset kamu"]
    C --> D["4. Visualisasi beberapa\ngambar + bounding box"]
    D --> E["5. Training awal\n(10 epoch, cek apakah berjalan)"]
    E --> F["6. Training penuh\n(50-100 epoch)"]
    F --> G["7. Evaluasi hasil\n(model.val())"]
    G --> H["8. Test dengan\ngambar/video baru"]
    
    style A fill:#00b894,stroke:#fff,color:#fff
    style B fill:#fdcb6e,stroke:#fff,color:#2d3436
    style C fill:#fdcb6e,stroke:#fff,color:#2d3436
    style D fill:#fdcb6e,stroke:#fff,color:#2d3436
    style E fill:#0984e3,stroke:#fff,color:#fff
    style F fill:#0984e3,stroke:#fff,color:#fff
    style G fill:#6c5ce7,stroke:#fff,color:#fff
    style H fill:#e84393,stroke:#fff,color:#fff
```

---

## 📖 Glosarium (Istilah-istilah Penting)

| Istilah | Penjelasan |
|---------|------------|
| **YOLO** | "You Only Look Once" — arsitektur AI yang bisa mendeteksi objek dalam gambar dengan **sangat cepat** (real-time) |
| **Object Detection** | Tugas AI untuk menemukan **di mana** objek berada dalam gambar dan **apa** objek itu |
| **Bounding Box** | Kotak persegi yang mengelilingi objek yang terdeteksi |
| **Epoch** | Satu kali AI melihat **seluruh** dataset training |
| **Batch** | Jumlah gambar yang diproses bersamaan dalam satu langkah |
| **Transfer Learning** | Menggunakan pengetahuan dari model yang sudah ditraining untuk tugas baru |
| **Fine-tuning** | Menyesuaikan model pretrained untuk dataset spesifik kamu |
| **Overfitting** | AI "menghafal" data training tapi gagal di data baru |
| **Underfitting** | AI belum cukup belajar (epoch terlalu sedikit, data terlalu sedikit) |
| **VRAM** | Video RAM — memori di GPU, menentukan seberapa besar batch/model yang bisa diproses |
| **mAP** | Mean Average Precision — skor utama untuk mengukur akurasi object detection |
| **IoU** | Intersection over Union — mengukur seberapa tepat bounding box prediksi vs kenyataan |
| **Precision** | Ketepatan — seberapa akurat prediksi positif AI |
| **Recall** | Kelengkapan — seberapa banyak objek sebenarnya yang berhasil ditemukan |
| **CUDA** | Platform komputasi paralel NVIDIA untuk mempercepat training di GPU |
| **PyTorch** | Framework deep learning yang digunakan YOLO |
| **Weights** | Parameter/pengetahuan AI yang disimpan dalam file `.pt` |
