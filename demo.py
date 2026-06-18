import os
from ultralytics import YOLO

# 1. Path model PyTorch (.pt) asli dan folder OpenVINO hasil export
pytorch_model_path = "result/finetune/yolov26m_FireAndSmoke/weights/best.pt"
openvino_model_path = "result/finetune/yolov26m_FireAndSmoke/weights/best_openvino_model"

# 2. Cek apakah folder OpenVINO sudah ada
if not os.path.exists(openvino_model_path):
    print("Folder OpenVINO belum ditemukan. Melakukan export model terlebih dahulu...")
    
    # Load model PyTorch asli
    model = YOLO(pytorch_model_path)
    
    # Export ke format OpenVINO (akan membuat folder 'best_openvino_model')
    model.export(format="openvino")
    print("Export ke OpenVINO selesai!")

# 3. Load model menggunakan format OpenVINO (jauh lebih cepat untuk CPU & webcam)
print(f"Memuat model OpenVINO dari: {openvino_model_path} ...")
model = YOLO(openvino_model_path)

# 4. Jalankan deteksi real-time menggunakan webcam
# - source="0": Menggunakan webcam utama.
# - show=True: Menampilkan jendela live video dengan kotak deteksi.
# - conf=0.5: Hanya mendeteksi jika kecocokan/confidence di atas 50%.
print("Membuka webcam... Tekan tombol 'q' pada jendela video untuk berhenti.")
model.predict(source="0", show=True, conf=0.5)