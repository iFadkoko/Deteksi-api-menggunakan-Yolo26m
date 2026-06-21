"""
===========================================================================
 webcamLaptopAIGenerated.py
 Script Deteksi Kebakaran & Asap (Fire & Smoke) via Webcam
 Dioptimasi untuk: Intel Core i5-1135G7 (Tiger Lake) — Tanpa GPU
 ===========================================================================

 Menggunakan PyTorch langsung di CPU (bukan OpenVINO) karena:
 - OpenVINO export untuk YOLOv26m menghasilkan NaN pada bounding box
 - PyTorch CPU memberikan akurasi 100% sesuai model asli
 - Optimasi lain (threading, resolusi, warmup) tetap diterapkan

 Optimasi yang diterapkan:
 1. PyTorch CPU       → Akurasi penuh, tanpa konversi model
 2. imgsz=480         → Resolusi lebih kecil = inference lebih cepat
 3. Threading         → Capture webcam di thread terpisah dari inference
 4. Buffer minimal    → cv2 buffer = 1 frame (mengurangi latency)
 5. Warmup            → Pemanasan model sebelum loop utama
 6. FPS counter       → Monitoring performa real-time
 7. torch.no_grad()   → Hemat memori, sedikit lebih cepat
 8. torch.set_num_threads() → Optimasi jumlah thread CPU
===========================================================================
"""

import os
import sys
import cv2
import time
import threading
import argparse
import numpy as np
import torch
from collections import deque
from ultralytics import YOLO


# ==========================================================================
# KONFIGURASI — Sesuaikan sesuai kebutuhan
# ==========================================================================
CONFIG = {
    # --- Path Model ---
    "model_path": "result/finetune/yolov26m_FireAndSmoke/weights/best.pt",

    # --- Inference ---
    "conf_threshold": 0.5,       # Confidence threshold (0.0 - 1.0)
    "imgsz": 480,                # Resolusi inference
                                 # 320 = tercepat (~6-10 FPS)
                                 # 480 = balance  (~4-7 FPS) ← Recommended
                                 # 640 = terbaik  (~2-4 FPS)
    "device": "cpu",             # "cpu" — laptop i5-1135G7 tanpa NVIDIA GPU

    # --- Webcam ---
    "camera_id": 0,              # ID kamera (0 = default)
    "camera_width": 640,         # Resolusi capture webcam
    "camera_height": 480,
    "camera_fps": 30,            # FPS target webcam

    # --- Performa ---
    "warmup_runs": 3,            # Jumlah warmup inference sebelum mulai
    "show_fps": True,            # Tampilkan FPS di layar
    "max_det": 20,               # Maksimal deteksi per frame
    "num_threads": 8,            # Jumlah CPU threads (i5-1135G7 = 4C/8T)

    # --- Threading ---
    "threaded_capture": True,    # Capture webcam di thread terpisah
}


# ==========================================================================
# KELAS: Threaded Video Capture
# ==========================================================================
class ThreadedVideoCapture:
    """
    Capture video di thread terpisah agar tidak blocking inference.
    Mengurangi latency karena frame selalu tersedia saat inference selesai.
    """

    def __init__(self, source=0, width=640, height=480, fps=30):
        self.cap = cv2.VideoCapture(source, cv2.CAP_DSHOW)  # DirectShow untuk Windows

        # Set properti kamera
        self.cap.set(cv2.CAP_PROP_FRAME_WIDTH, width)
        self.cap.set(cv2.CAP_PROP_FRAME_HEIGHT, height)
        self.cap.set(cv2.CAP_PROP_FPS, fps)
        self.cap.set(cv2.CAP_PROP_BUFFERSIZE, 1)  # Buffer minimal = latency minimal

        if not self.cap.isOpened():
            raise RuntimeError("ERROR: Webcam tidak bisa dibuka!")

        # Baca actual properties
        actual_w = int(self.cap.get(cv2.CAP_PROP_FRAME_WIDTH))
        actual_h = int(self.cap.get(cv2.CAP_PROP_FRAME_HEIGHT))
        actual_fps = self.cap.get(cv2.CAP_PROP_FPS)
        print(f"  Webcam aktif: {actual_w}x{actual_h} @ {actual_fps:.0f} FPS")

        self.ret = False
        self.frame = None
        self.stopped = False
        self.lock = threading.Lock()

        # Baca frame pertama
        self.ret, self.frame = self.cap.read()

    def start(self):
        """Mulai thread capture."""
        t = threading.Thread(target=self._update, daemon=True)
        t.start()
        return self

    def _update(self):
        """Loop capture di background thread."""
        while not self.stopped:
            ret, frame = self.cap.read()
            with self.lock:
                self.ret = ret
                self.frame = frame

    def read(self):
        """Baca frame terbaru (non-blocking)."""
        with self.lock:
            return self.ret, self.frame.copy() if self.frame is not None else None

    def release(self):
        """Stop thread dan release kamera."""
        self.stopped = True
        time.sleep(0.1)
        self.cap.release()

    def isOpened(self):
        return self.cap.isOpened()


# ==========================================================================
# KELAS: FPS Counter
# ==========================================================================
class FPSCounter:
    """Hitung FPS rata-rata menggunakan sliding window."""

    def __init__(self, window_size=30):
        self.timestamps = deque(maxlen=window_size)
        self.inference_times = deque(maxlen=window_size)

    def tick(self, inference_ms=None):
        self.timestamps.append(time.perf_counter())
        if inference_ms is not None:
            self.inference_times.append(inference_ms)

    @property
    def fps(self):
        if len(self.timestamps) < 2:
            return 0.0
        elapsed = self.timestamps[-1] - self.timestamps[0]
        return (len(self.timestamps) - 1) / elapsed if elapsed > 0 else 0.0

    @property
    def avg_inference_ms(self):
        return sum(self.inference_times) / len(self.inference_times) if self.inference_times else 0.0


# ==========================================================================
# FUNGSI: Warmup model
# ==========================================================================
def warmup_model(model, imgsz, device, runs=3):
    """
    Jalankan beberapa inference dummy untuk 'pemanasan' model.
    Ini penting karena inference pertama selalu lebih lambat
    (kompilasi JIT, alokasi memori, dll).
    """
    print(f"  Warming up model ({runs} runs)...", end=" ", flush=True)
    dummy = np.random.randint(0, 255, (imgsz, imgsz, 3), dtype=np.uint8)
    for i in range(runs):
        model.predict(dummy, imgsz=imgsz, verbose=False, device=device)
        print(f"#{i+1}", end=" ", flush=True)
    print("✓ Done!")


# ==========================================================================
# FUNGSI: Draw overlay informasi
# ==========================================================================
def draw_info_overlay(frame, fps_counter, frame_count, device_info, detections=0):
    """Gambar overlay informasi FPS, inference time, dll di frame."""
    h, w = frame.shape[:2]

    # Background semi-transparan untuk info panel
    overlay = frame.copy()
    cv2.rectangle(overlay, (10, 10), (340, 140), (0, 0, 0), -1)
    cv2.addWeighted(overlay, 0.6, frame, 0.4, 0, frame)

    # Teks informasi
    font = cv2.FONT_HERSHEY_SIMPLEX
    color_green = (0, 255, 100)
    color_white = (255, 255, 255)
    color_yellow = (0, 255, 255)
    color_cyan = (255, 255, 0)

    fps = fps_counter.fps
    inf_ms = fps_counter.avg_inference_ms

    # Warna FPS berdasarkan performa
    if fps >= 15:
        fps_color = color_green
    elif fps >= 8:
        fps_color = color_yellow
    else:
        fps_color = (0, 0, 255)  # Merah

    cv2.putText(frame, f"FPS: {fps:.1f}", (20, 38), font, 0.7, fps_color, 2)
    cv2.putText(frame, f"Inference: {inf_ms:.1f} ms", (20, 63), font, 0.55, color_white, 1)
    cv2.putText(frame, f"Device: {device_info}", (20, 88), font, 0.5, color_cyan, 1)
    cv2.putText(frame, f"Detections: {detections}", (20, 113), font, 0.55, color_yellow, 1)
    cv2.putText(frame, f"Frame: #{frame_count}", (20, 133), font, 0.4, (180, 180, 180), 1)

    # Petunjuk di bagian bawah
    cv2.putText(frame, "Tekan 'Q' untuk keluar | 'S' untuk screenshot",
                (10, h - 15), font, 0.45, (200, 200, 200), 1)

    return frame


# ==========================================================================
# FUNGSI: Simpan screenshot
# ==========================================================================
def save_screenshot(frame, output_dir="screenshots"):
    """Simpan frame sebagai screenshot."""
    os.makedirs(output_dir, exist_ok=True)
    timestamp = time.strftime("%Y%m%d_%H%M%S")
    filename = os.path.join(output_dir, f"detection_{timestamp}.jpg")
    cv2.imwrite(filename, frame, [cv2.IMWRITE_JPEG_QUALITY, 95])
    print(f"  📸 Screenshot disimpan: {filename}")
    return filename


# ==========================================================================
# FUNGSI UTAMA
# ==========================================================================
def main():
    parser = argparse.ArgumentParser(
        description="Fire & Smoke Detection - Optimized for Intel i5-1135G7 (PyTorch CPU)"
    )
    parser.add_argument("--conf", type=float, default=None,
                        help=f"Confidence threshold (default: {CONFIG['conf_threshold']})")
    parser.add_argument("--imgsz", type=int, default=None,
                        help=f"Resolusi inference (default: {CONFIG['imgsz']})")
    parser.add_argument("--camera", type=int, default=None,
                        help=f"Camera ID (default: {CONFIG['camera_id']})")
    parser.add_argument("--no-thread", action="store_true",
                        help="Disable threaded capture")
    parser.add_argument("--no-fps", action="store_true",
                        help="Sembunyikan overlay FPS")
    parser.add_argument("--threads", type=int, default=None,
                        help=f"Jumlah CPU threads (default: {CONFIG['num_threads']})")
    args = parser.parse_args()

    # Override config dari argumen
    if args.conf is not None:
        CONFIG["conf_threshold"] = args.conf
    if args.imgsz is not None:
        CONFIG["imgsz"] = args.imgsz
    if args.camera is not None:
        CONFIG["camera_id"] = args.camera
    if args.no_thread:
        CONFIG["threaded_capture"] = False
    if args.no_fps:
        CONFIG["show_fps"] = False
    if args.threads is not None:
        CONFIG["num_threads"] = args.threads

    # --- Header ---
    print("=" * 60)
    print(" 🔥 Fire & Smoke Detection — i5-1135G7 (PyTorch CPU)")
    print("=" * 60)
    print()

    # --- Step 1: Optimasi CPU ---
    print("[1/4] Mengonfigurasi CPU...")
    torch.set_num_threads(CONFIG["num_threads"])
    print(f"  ✓ PyTorch CPU threads: {torch.get_num_threads()}")
    print(f"  ✓ torch.no_grad() aktif (hemat memori)")

    # --- Step 2: Load model ---
    print("[2/4] Memuat model PyTorch...")
    model_path = CONFIG["model_path"]
    if not os.path.exists(model_path):
        print(f"  ✗ ERROR: Model tidak ditemukan: {model_path}")
        sys.exit(1)

    model = YOLO(model_path)
    device_info = f"PyTorch ({CONFIG['device']})"
    print(f"  ✓ Model dimuat: {model_path}")
    print(f"  ✓ Device: {device_info}")
    print(f"  ✓ Resolusi inference: {CONFIG['imgsz']}px")
    print(f"  ✓ Confidence threshold: {CONFIG['conf_threshold']}")

    # --- Step 3: Warmup ---
    print("[3/4] Pemanasan model...")
    warmup_model(model, CONFIG["imgsz"], CONFIG["device"], CONFIG["warmup_runs"])

    # --- Step 4: Buka webcam ---
    print("[4/4] Membuka webcam...")

    if CONFIG["threaded_capture"]:
        cap = ThreadedVideoCapture(
            source=CONFIG["camera_id"],
            width=CONFIG["camera_width"],
            height=CONFIG["camera_height"],
            fps=CONFIG["camera_fps"],
        )
        cap.start()
        print("  ✓ Threaded capture aktif (latency rendah)")
    else:
        cap = cv2.VideoCapture(CONFIG["camera_id"], cv2.CAP_DSHOW)
        cap.set(cv2.CAP_PROP_FRAME_WIDTH, CONFIG["camera_width"])
        cap.set(cv2.CAP_PROP_FRAME_HEIGHT, CONFIG["camera_height"])
        cap.set(cv2.CAP_PROP_FPS, CONFIG["camera_fps"])
        cap.set(cv2.CAP_PROP_BUFFERSIZE, 1)
        if not cap.isOpened():
            print("  ✗ ERROR: Webcam tidak bisa dibuka!")
            return
        print("  ✓ Standard capture aktif")

    print()
    print("=" * 60)
    print(" ▶ Deteksi berjalan! Tekan 'Q' untuk berhenti.")
    print("   Tekan 'S' untuk screenshot.")
    print("=" * 60)
    print()

    # --- Loop Utama ---
    fps_counter = FPSCounter(window_size=60)
    frame_count = 0

    try:
        with torch.no_grad():  # Matikan gradient tracking = hemat memori & sedikit lebih cepat
            while True:
                # Capture frame
                ret, frame = cap.read()
                if not ret or frame is None:
                    print("  ⚠ Frame kosong, mencoba lagi...")
                    time.sleep(0.01)
                    continue

                frame_count += 1

                # --- Inference ---
                t_start = time.perf_counter()

                results = model.predict(
                    source=frame,
                    imgsz=CONFIG["imgsz"],
                    conf=CONFIG["conf_threshold"],
                    verbose=False,
                    max_det=CONFIG["max_det"],
                    device=CONFIG["device"],
                )

                t_end = time.perf_counter()
                inference_ms = (t_end - t_start) * 1000

                # Ambil hasil
                result = results[0]

                # Hitung jumlah deteksi
                num_detections = len(result.boxes) if result.boxes is not None else 0

                # Annotasi frame
                annotated_frame = result.plot()

                # Overlay informasi
                if CONFIG["show_fps"]:
                    fps_counter.tick(inference_ms)
                    annotated_frame = draw_info_overlay(
                        annotated_frame,
                        fps_counter,
                        frame_count,
                        device_info,
                        detections=num_detections,
                    )

                # Tampilkan
                cv2.imshow("Fire & Smoke Detection (i5-1135G7 PyTorch CPU)", annotated_frame)

                # Handle keyboard input
                key = cv2.waitKey(1) & 0xFF
                if key == ord('q') or key == ord('Q'):
                    print("\n  🛑 Dihentikan oleh pengguna.")
                    break
                elif key == ord('s') or key == ord('S'):
                    save_screenshot(annotated_frame)

    except KeyboardInterrupt:
        print("\n  🛑 Dihentikan (Ctrl+C).")

    finally:
        # --- Cleanup ---
        print()
        print("=" * 60)
        print(" 📊 Statistik Sesi")
        print("=" * 60)
        print(f"  Total frame diproses : {frame_count}")
        print(f"  FPS rata-rata        : {fps_counter.fps:.1f}")
        print(f"  Inference rata-rata  : {fps_counter.avg_inference_ms:.1f} ms")
        print("=" * 60)

        cap.release()
        cv2.destroyAllWindows()
        print("  ✓ Selesai. Webcam dan window ditutup.")


# ==========================================================================
# Entry Point
# ==========================================================================
if __name__ == "__main__":
    main()
