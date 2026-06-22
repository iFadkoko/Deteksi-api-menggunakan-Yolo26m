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
    "model_path" : "result/finetune/yolov26m_FireAndSmoke/weights/best.pt",
    "openVINO_path" : "result/finetune/yolov26m_FireAndSmoke/weights/best_openvino_model"
    
    # === Runing demo configuration === 
    "conf_detection" : 0.35,
    "image_size": 640,
    "device" : "gpu",
    "backend" : "openVINO"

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
    def avg_inference_ms(self)
        return sum(self.inference_times) / len(self.inference_times) if self.inference_times else 0.0
