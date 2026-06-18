import os
from ultralytics import YOLO

# 1. Path model PyTorch (.pt) asli dan folder OpenVINO hasil export
pytorch_model_path = "result/finetune/yolov26m_FireAndSmoke/weights/best.pt"
openvino_model_path = "result/finetune/yolov26m_FireAndSmoke/weights/best_openvino_model"

# 3. Load model menggunakan format OpenVINO (jauh lebih cepat untuk CPU & webcam)
print(f"Memuat model OpenVINO dari: {openvino_model_path} ...")
model = YOLO(openvino_model_path)

print("Membuka webcam... Tekan tombol 'q' pada jendela video untuk berhenti.")
model.predict(source="0", show=True, conf=0.5)