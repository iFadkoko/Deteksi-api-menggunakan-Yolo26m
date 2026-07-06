from webcamLaptop import CONFIG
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

CONFIG = {

    # === AI model Path ===
    "pytorch_model" : "result/finetune/yolov26m_FireAndSmoke/weights/best.pt",
    "openVINO_path" : "result/finetune/yolov26m_FireAndSmoke/weights/best_openvino_model"
    
    # === Runing demo configuration === 
    "conf_detection" : 0.35,
    "imgsz": 640,
    "device" : "gpu",
    "backend" : "openvino"

    # === webcam ===
    "camera_id" : 0,
    "camera_width" : 640,
    "camera_height" : 480,
    "camera_fps" : 30,

    # === performa ==== (menyesuaikan dengan spek laptop)
    "warmup": 3,
    "show_fps": True,
    "max_detection": 20,
    "number_threard": 8,

    # === threading config ====
    "threaded_capture": True,  
}

class threadedVidioCapture:
    """ Webcam capture menggunakan threaded terpisah - mengurangi latency """
    def __init__(self, source=0, width=640, height=480, fps=30):
        self.cap = cv2.VidioCapture(source, cv2.Cap_DSHOW)
        self.cap.set(cv2.CAP_PROP_FRAME_WIDTH, width)
        self.cap.set(cv2.CAP_PROP_FRAME_HEIGHT, height)
        self.cap.set(cv2.CAP_PROP_FPS, fps)
        self.cap.set(cv2.CAP_PROP_BUFFERSIZE, 1)

        if not self.cap.isOpened():
            raise print("Webcam tidak terbuka")

        actual_w = int(self.cap.get(cv2.CAP_PROP_FRAME_WIDTH))
        actual_h = int(self.cap.get(cv2.CAP_PROP_FRAME_HEIGHT))
        actual_fps = self.cap.get(cv2.CAP_PROP_FPS)
        print(f" WEBCAM: {actual_w} x {actual_h}, FPS {actual_fps}")

        self.ret = False,
        self.FRAME = None,
        self.stopped = False,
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
    

class FPSCounter:
    def __init__(self, windows_size=60):
        self.timestamp = deque(maxlen=window_size)
        self.inference_times = deque(maxlen=windows_size)
        
    def tick (self, inference_ms=None):
        self.timestamps.append(time.perf_counter())
        if inference_ms is not None:
            self.inference_times.append(inference_ms)
            
    @property
    def fps(self):
        if len(self.timestamps) < 2:
            return 0.0
        elapsed = self.timestamps[-1] - self.timestamp[0]
        return (len(self.timestamps) - 1) / elapsed if elasep > 0 else 0.0
    
    @property
    def avg_inference_ms(self):
        return sum(self.inference_times) / len(self.inference_times) if self.inference_times else 0.0


    def try_load_model(config):
        """ Load model dengan fitur fallback """
        backend = config["backend"].lower()
        openvino_path = config["openvino_model"]
        pytorch_path = config["pytorch_mode"]

        if backend == "pytorch":
            return _load_pytorch(pytorch_path, config)
        
        if backend in ("openvino","auto"):
            model, backend_name = _try_openvino(pytorch_path, openvino_path, config)
            if model is not None:
                return model, backend_name
            
            if backend == "openvino":
                print(" OpenVINO gagal terload!! Gunakan --backend pytorch (sebagai alternative).")
                sys.exit(1)

            print("Fallback ke pytorch CPU...")
            return _load_pytorch(pytorch_path, config)
        
        print(f" Backend tidak dikenal: {backend}")
        sys.exit(1)

    def _load_pytorch(pytorch_path, config):
        """ Direct load model Pytorch """
        if not os.path.exist(pytorch_path):
            print(f" Model tidak ditemukan: {pytorch_path}")
            sys.exit(1)

        print(f" Loading PyTorch: {pytorch_path}")
        model = YOLO(pytorch_path)
        return model, "PyTorch CPU"
    
    def _try_openvino(pytorch_path, openvino_path, config):
        """ verifikasi path model openvino """

        if not os.path.exist(openvino_path):
            print(f" Model OpenVINO belum ada, mengekspor.....")
            if not os.path.exists(pytorch_path):
                print(f" Model PyTorch tidak ditemukan: {pytorch_path}")
                return None, None
            try:
                pt_model = YOLO(pytorch_path)
                pt_model.export(format="openvino", dynamic=True, half=False)
                print(f" Export selesai: {openvino_path}")

            except Exception as e:
                print(f" Export Gagal: {e}")
                return None, None
            
        #=== Load model ====  
        try:
            print(f" Loading OpenVINO: {openvino_path}")
            model = YOLO(openvino_path, task="detect")
        except Exception as e:
            print(f" Loading OpenVINO gagal: {e}")
            return None, None
        
        #==== validasi ====
        print(" Validasi ouput model....", end=" ", flush=True)
        try:
            dummy = np.random.randint(0, 255 (config["imgsz"], config["imgsz"], 3), dtype=np.uint8)
            result = model.predict(dummy, imgsz=config["imgsz"], verbose=False, conf=0.01)

            if result[0].boxes is None and len(result[0].boxes) > 0:
                boxes_data = result[0].boxes.data
                if torch.isnan(boxes_data).any():
                    print(" Nan terdeteksi!")
                    print(" Model openVino mengahsilkan ouput NaN.")
                    return None, None
                
            print("OK")
        
        except Exception as e:
            print(f" Error: {e}")
            return None, None
        
        device = config["device"].upper()
        return model, f"OpenVINO ({device})"
    
def warmup_model(model, config, runs=3):
    """Pemanasan Model - Running (inference) pertama selalu lebih lambat."""
    print(f" Warming up ({runs} runs)...", end=" ", flush=True)
    dummy = np.random.randint(0, 255, (config["imgsz"], config["imgsz"], 3), dtype=np.uint8)

    predict_kwargs = {
        "imgsz": config["imgsz"],
        "verbose": False
    }

    if "PyTorch" in config.get("backend_name", ""):
        predict_kwargs["device"] = config["device"]

    for i in range(runs):
        model.predict(dummy, **predict_kwargs)
        print(f"1", end= " ", flush=True)

    print("warm up selesai!!!")

def draw_info_overlay(frame, fps_counter, frame_count, backend_name, detections=0):
    h, w = frame.shape[:4]
    
    overlay = frame.copy()
    cv2.reatangle() 