"""
===========================================================================
 webcamLaptop.py
 Deteksi Kebakaran & Asap via Webcam — Intel i5-1135G7 (16GB RAM)
 ===========================================================================

 Strategi:
 - Coba OpenVINO dulu (lebih cepat di Intel CPU/iGPU)
 - Jika OpenVINO gagal atau menghasilkan NaN → fallback ke PyTorch CPU
 - Semua optimasi diterapkan otomatis berdasarkan hardware

 Fitur:
 1. Auto-detect backend (OpenVINO vs PyTorch)
 2. Auto-export OpenVINO jika belum ada (dynamic=True, half=False)
 3. NaN detection & auto-fallback
 4. Threaded webcam capture (latency rendah)
 5. Warmup model sebelum loop
 6. FPS + inference time overlay
 7. Screenshot (tekan 'S')
 8. Optimasi CPU threads untuk i5-1135G7 (4C/8T)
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
from pathlib import Path

# Mendapatkan path absolut dari root project (parent dari folder inference)
PROJECT_ROOT = Path(__file__).resolve().parent.parent

# Deteksi path model PyTorch dan OpenVINO secara otomatis
best_in_models = PROJECT_ROOT / "Models" / "best.pt"
best_in_results = PROJECT_ROOT / "Result" / "finetune" / "yolov26m_FireAndSmoke" / "weights" / "best.pt"

pytorch_path = str(best_in_models if best_in_models.exists() else best_in_results)
openvino_path = r"C:\Coding\TA\TUGAS AKHIR FINAL FORM\Fire-and-Smoke-YOLO26m\result\finetune\yolov26m_FireAndSmoke\weights\best_openvino_model"

# ==========================================================================
# KONFIGURASI
# ==========================================================================
CONFIG = {
    # --- Path Model ---
    "pytorch_model": pytorch_path,
    "openvino_model": openvino_path,

    # --- Inference ---
    "conf_threshold": 0.35, 
    "imgsz": 640,           
    "device": "cpu",        
    "backend": "auto",      
                            

    # --- Webcam ---
    "camera_id": 0,
    "camera_width": 1280,
    "camera_height": 720,
    "camera_fps": 30,

    # --- Performa ---
    "warmup_runs": 3,
    "show_fps": True,
    "max_det": 20,
    "num_threads": 8,            

    # --- Threading ---
    "threaded_capture": True,
}


# ==========================================================================
# Threaded Video Capture
# ==========================================================================
class ThreadedVideoCapture:
    """Webcam capture di thread terpisah — mengurangi latency."""

    def __init__(self, source=0, width=640, height=480, fps=30):
        self.cap = cv2.VideoCapture(source, cv2.CAP_DSHOW)
        self.cap.set(cv2.CAP_PROP_FRAME_WIDTH, width)
        self.cap.set(cv2.CAP_PROP_FRAME_HEIGHT, height)
        self.cap.set(cv2.CAP_PROP_FPS, fps)
        self.cap.set(cv2.CAP_PROP_BUFFERSIZE, 1)

        if not self.cap.isOpened():
            raise RuntimeError("Webcam tidak bisa dibuka!")

        actual_w = int(self.cap.get(cv2.CAP_PROP_FRAME_WIDTH))
        actual_h = int(self.cap.get(cv2.CAP_PROP_FRAME_HEIGHT))
        actual_fps = self.cap.get(cv2.CAP_PROP_FPS)
        print(f"  Webcam: {actual_w}x{actual_h} @ {actual_fps:.0f} FPS")

        self.ret = False
        self.frame = None
        self.stopped = False
        self.lock = threading.Lock()
        self.ret, self.frame = self.cap.read()

    def start(self):
        threading.Thread(target=self._update, daemon=True).start()
        return self

    def _update(self):
        while not self.stopped:
            ret, frame = self.cap.read()
            with self.lock:
                self.ret = ret
                self.frame = frame

    def read(self):
        with self.lock:
            return self.ret, self.frame.copy() if self.frame is not None else None

    def release(self):
        self.stopped = True
        time.sleep(0.1)
        self.cap.release()

    def isOpened(self):
        return self.cap.isOpened()


# ==========================================================================
# FPS Counter
# ==========================================================================
class FPSCounter:
    def __init__(self, window_size=60):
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
# Model Loading — dengan auto-fallback
# ==========================================================================
def load_model_with_fallback(config):
    """
    Strategi loading:
    1. backend="openvino" → Load OpenVINO, auto-export jika belum ada
    2. backend="pytorch"  → Load PyTorch langsung
    3. backend="auto"     → Coba OpenVINO, jika gagal/NaN → fallback PyTorch
    """
    backend = config["backend"].lower()
    pytorch_path = config["pytorch_model"]
    openvino_path = config["openvino_model"]

    if backend == "pytorch":
        return _load_pytorch(pytorch_path, config)

    if backend in ("openvino", "auto"):
        model, backend_name = _try_openvino(pytorch_path, openvino_path, config)
        if model is not None:
            return model, backend_name

        if backend == "openvino":
            print("  ✗ OpenVINO gagal! Gunakan --backend pytorch sebagai alternatif.")
            sys.exit(1)

        # auto → fallback ke PyTorch
        print("  ⚠ Fallback ke PyTorch CPU...")
        return _load_pytorch(pytorch_path, config)

    print(f"  ✗ Backend tidak dikenal: {backend}")
    sys.exit(1)


def _load_pytorch(pytorch_path, config):
    """Load model PyTorch langsung."""
    if not os.path.exists(pytorch_path):
        print(f"  ✗ Model tidak ditemukan: {pytorch_path}")
        sys.exit(1)

    print(f"  Loading PyTorch: {pytorch_path}")
    model = YOLO(pytorch_path)
    return model, "PyTorch (cpu)"


def _try_openvino(pytorch_path, openvino_path, config):
    """Coba load OpenVINO, return None jika gagal."""

    # Auto-export jika belum ada
    if not os.path.exists(openvino_path):
        print(f"  ⚠ Model OpenVINO belum ada, mengekspor...")
        if not os.path.exists(pytorch_path):
            print(f"  ✗ Model PyTorch tidak ditemukan: {pytorch_path}")
            return None, None
        try:
            pt_model = YOLO(pytorch_path)
            pt_model.export(format="openvino", dynamic=True, half=False)
            print(f"  ✓ Export selesai: {openvino_path}")
        except Exception as e:
            print(f"  ✗ Export gagal: {e}")
            return None, None

    # Load model OpenVINO
    try:
        print(f"  Loading OpenVINO: {openvino_path}")
        model = YOLO(openvino_path, task="detect")
    except Exception as e:
        print(f"  ✗ Load OpenVINO gagal: {e}")
        return None, None

    # Validasi: test inference untuk cek NaN
    print("  Validasi output model...", end=" ", flush=True)
    try:
        dummy = np.random.randint(0, 255, (config["imgsz"], config["imgsz"], 3), dtype=np.uint8)
        results = model.predict(dummy, imgsz=config["imgsz"], verbose=False, conf=0.01)

        # Cek apakah ada NaN di output
        if results[0].boxes is not None and len(results[0].boxes) > 0:
            boxes_data = results[0].boxes.data
            if torch.isnan(boxes_data).any():
                print("✗ NaN terdeteksi!")
                print("  ⚠ Model OpenVINO menghasilkan output NaN.")
                print("    Kemungkinan penyebab: versi OpenVINO terlalu lama untuk YOLOv26.")
                print("    Tips: jalankan 'pip install -U openvino' lalu re-export.")
                return None, None

        print("✓ OK")
    except Exception as e:
        print(f"✗ Error: {e}")
        return None, None

    device = config["device"].upper()
    return model, f"OpenVINO ({device})"


# ==========================================================================
# Warmup
# ==========================================================================
def warmup_model(model, config, runs=3):
    """Pemanasan model — inference pertama selalu lebih lambat."""
    print(f"  Warming up ({runs} runs)...", end=" ", flush=True)
    dummy = np.random.randint(0, 255, (config["imgsz"], config["imgsz"], 3), dtype=np.uint8)

    predict_kwargs = {
        "imgsz": config["imgsz"],
        "verbose": False,
    }
    # Hanya pass device untuk PyTorch, bukan OpenVINO
    if "PyTorch" in config.get("_backend_name", ""):
        predict_kwargs["device"] = config["device"]

    for i in range(runs):
        model.predict(dummy, **predict_kwargs)
        print(f"#{i+1}", end=" ", flush=True)
    print("✓")


# ==========================================================================
# Draw Overlay
# ==========================================================================
BOX_COLORS = {
    # Format warna OpenCV adalah BGR, bukan RGB.
    "fire": (255, 0, 0),        # biru, kontras dengan warna api
    "smoke": (255, 0, 255),     # ungu, kontras dengan asap
    "nonfire": (235, 206, 135), # biru muda
    "light": (0, 255, 255),     # kuning
}


def draw_detection_boxes(frame, result):
    """Gambar bounding box tipis dengan label kecil dan warna per kelas."""
    annotated = frame.copy()
    if result.boxes is None:
        return annotated

    font = cv2.FONT_HERSHEY_SIMPLEX
    font_scale = 0.42
    line_thickness = 1
    text_thickness = 1

    for box in result.boxes:
        x1, y1, x2, y2 = map(int, box.xyxy[0].cpu().tolist())
        confidence = float(box.conf[0])
        class_id = int(box.cls[0])
        class_name = str(result.names[class_id])
        color = BOX_COLORS.get(class_name.lower(), (255, 255, 255))
        label = f"{class_name} {confidence:.0%}"

        cv2.rectangle(annotated, (x1, y1), (x2, y2), color, line_thickness)
        (text_w, text_h), baseline = cv2.getTextSize(
            label, font, font_scale, text_thickness
        )
        label_y1 = max(0, y1 - text_h - baseline - 5)
        label_y2 = max(text_h + baseline + 5, y1)
        cv2.rectangle(annotated, (x1, label_y1), (x1 + text_w + 6, label_y2), color, -1)
        cv2.putText(
            annotated, label, (x1 + 3, label_y2 - baseline - 2),
            font, font_scale, (20, 20, 20), text_thickness, cv2.LINE_AA,
        )

    return annotated


def draw_info_overlay(frame, fps_counter, frame_count, backend_name, detections=0):
    h, w = frame.shape[:2]

    overlay = frame.copy()
    cv2.rectangle(overlay, (10, 10), (340, 140), (0, 0, 0), -1)
    cv2.addWeighted(overlay, 0.6, frame, 0.4, 0, frame)

    font = cv2.FONT_HERSHEY_SIMPLEX
    fps = fps_counter.fps
    inf_ms = fps_counter.avg_inference_ms

    # Warna FPS adaptif
    fps_color = (0, 255, 100) if fps >= 15 else (0, 255, 255) if fps >= 8 else (0, 0, 255)

    cv2.putText(frame, f"FPS: {fps:.1f}", (20, 38), font, 0.7, fps_color, 2)
    cv2.putText(frame, f"Inference: {inf_ms:.1f} ms", (20, 63), font, 0.55, (255, 255, 255), 1)
    cv2.putText(frame, f"Backend: {backend_name}", (20, 88), font, 0.5, (255, 255, 0), 1)
    cv2.putText(frame, f"Detections: {detections}", (20, 113), font, 0.55, (0, 255, 255), 1)
    cv2.putText(frame, f"Frame: #{frame_count}", (20, 133), font, 0.4, (180, 180, 180), 1)

    cv2.putText(frame, "Q = Quit | S = Screenshot",
                (10, h - 15), font, 0.45, (200, 200, 200), 1)

    return frame


# ==========================================================================
# Screenshot
# ==========================================================================
def save_screenshot(frame, output_dir=None):
    if output_dir is None:
        output_dir = str(PROJECT_ROOT / "Screenshots")
    os.makedirs(output_dir, exist_ok=True)
    timestamp = time.strftime("%Y%m%d_%H%M%S")
    filename = os.path.join(output_dir, f"detection_{timestamp}.jpg")
    cv2.imwrite(filename, frame, [cv2.IMWRITE_JPEG_QUALITY, 95])
    print(f"  📸 Screenshot: {filename}")


# ==========================================================================
# MAIN
# ==========================================================================
def main():
    parser = argparse.ArgumentParser(
        description="Fire & Smoke Detection — Intel i5-1135G7 Optimized"
    )
    parser.add_argument("--conf", type=float, default=None,
                        help="Confidence threshold")
    parser.add_argument("--imgsz", type=int, default=None,
                        help="Resolusi inference (320/480/640)")
    parser.add_argument("--camera", type=int, default=None,
                        help="Camera ID")
    parser.add_argument("--backend", type=str, default=None,
                        choices=["auto", "openvino", "pytorch"],
                        help="Backend inference (default: auto)")
    parser.add_argument("--device", type=str, default=None,
                        choices=["cpu", "gpu"],
                        help="Device (cpu atau gpu untuk Intel Iris Xe)")
    parser.add_argument("--no-thread", action="store_true",
                        help="Nonaktifkan threaded capture")
    parser.add_argument("--no-fps", action="store_true",
                        help="Sembunyikan overlay FPS")
    args = parser.parse_args()

    # Override config
    if args.conf is not None:
        CONFIG["conf_threshold"] = args.conf
    if args.imgsz is not None:
        CONFIG["imgsz"] = args.imgsz
    if args.camera is not None:
        CONFIG["camera_id"] = args.camera
    if args.backend is not None:
        CONFIG["backend"] = args.backend
    if args.device is not None:
        CONFIG["device"] = args.device
    if args.no_thread:
        CONFIG["threaded_capture"] = False
    if args.no_fps:
        CONFIG["show_fps"] = False

    # --- Header ---
    print()
    print("=" * 60)
    print(" 🔥 Fire & Smoke Detection")
    print("    Intel i5-1135G7 | 16GB RAM")
    print("=" * 60)
    print()

    # --- Step 1: CPU config ---
    print("[1/4] Konfigurasi CPU...")
    torch.set_num_threads(CONFIG["num_threads"])
    print(f"  ✓ CPU threads: {torch.get_num_threads()}")

    # --- Step 2: Load model ---
    print("[2/4] Memuat model...")
    model, backend_name = load_model_with_fallback(CONFIG)
    CONFIG["_backend_name"] = backend_name
    print(f"  ✓ Backend aktif: {backend_name}")
    print(f"  ✓ imgsz: {CONFIG['imgsz']}px | conf: {CONFIG['conf_threshold']}")

    # --- Step 3: Warmup ---
    print("[3/4] Pemanasan model...")
    warmup_model(model, CONFIG, CONFIG["warmup_runs"])

    # --- Step 4: Webcam ---
    print("[4/4] Membuka webcam...")
    if CONFIG["threaded_capture"]:
        cap = ThreadedVideoCapture(
            source=CONFIG["camera_id"],
            width=CONFIG["camera_width"],
            height=CONFIG["camera_height"],
            fps=CONFIG["camera_fps"],
        )
        cap.start()
        print("  ✓ Threaded capture aktif")
    else:
        cap = cv2.VideoCapture(CONFIG["camera_id"], cv2.CAP_DSHOW)
        cap.set(cv2.CAP_PROP_FRAME_WIDTH, CONFIG["camera_width"])
        cap.set(cv2.CAP_PROP_FRAME_HEIGHT, CONFIG["camera_height"])
        cap.set(cv2.CAP_PROP_FPS, CONFIG["camera_fps"])
        cap.set(cv2.CAP_PROP_BUFFERSIZE, 1)
        if not cap.isOpened():
            print("  ✗ Webcam tidak bisa dibuka!")
            return
        print("  ✓ Standard capture aktif")

    print()
    print("=" * 60)
    print(" ▶ Deteksi aktif! Q = Quit | S = Screenshot")
    print("=" * 60)
    print()

    # --- Predict kwargs ---
    predict_kwargs = {
        "imgsz": CONFIG["imgsz"],
        "conf": CONFIG["conf_threshold"],
        "verbose": False,
        "max_det": CONFIG["max_det"],
    }
    if "PyTorch" in backend_name:
        predict_kwargs["device"] = CONFIG["device"]

    # --- Loop ---
    fps_counter = FPSCounter(window_size=60)
    frame_count = 0

    try:
        with torch.no_grad():
            while True:
                ret, frame = cap.read()
                if not ret or frame is None:
                    time.sleep(0.01)
                    continue

                frame_count += 1

                # Inference
                t0 = time.perf_counter()
                results = model.predict(source=frame, **predict_kwargs)
                t1 = time.perf_counter()
                inference_ms = (t1 - t0) * 1000

                result = results[0]

                # Filter NaN boxes (OpenVINO bisa menghasilkan NaN coordinates)
                if result.boxes is not None and len(result.boxes) > 0:
                    boxes_data = result.boxes.data
                    valid_mask = ~torch.isnan(boxes_data).any(dim=1)
                    if valid_mask.sum() < len(boxes_data):
                        result.boxes = result.boxes[valid_mask]

                num_det = len(result.boxes) if result.boxes is not None else 0

                # Annotasi bounding box tipis, label kecil, dan warna kustom.
                try:
                    annotated = draw_detection_boxes(frame, result)
                except (ValueError, RuntimeError):
                    annotated = frame.copy()

                # FPS overlay
                if CONFIG["show_fps"]:
                    fps_counter.tick(inference_ms)
                    annotated = draw_info_overlay(
                        annotated, fps_counter, frame_count,
                        backend_name, detections=num_det,
                    )

                cv2.imshow("Fire & Smoke Detection (i5-1135G7)", annotated)

                key = cv2.waitKey(1) & 0xFF
                if key == ord('q') or key == ord('Q'):
                    print("\n  🛑 Dihentikan oleh pengguna.")
                    break
                elif key == ord('s') or key == ord('S'):
                    save_screenshot(annotated)

    except KeyboardInterrupt:
        print("\n  🛑 Dihentikan (Ctrl+C).")

    finally:
        print()
        print("=" * 60)
        print(" 📊 Statistik Sesi")
        print("=" * 60)
        print(f"  Backend            : {backend_name}")
        print(f"  Total frame        : {frame_count}")
        print(f"  FPS rata-rata      : {fps_counter.fps:.1f}")
        print(f"  Inference rata-rata: {fps_counter.avg_inference_ms:.1f} ms")
        print("=" * 60)
        cap.release()
        cv2.destroyAllWindows()
        print("  ✓ Selesai.")


if __name__ == "__main__":
    main()
