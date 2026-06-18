from ultralytics import YOLO


def validateModel():
# 1. Load model terbaik hasil training kamu
    model = YOLO("result/finetune/yolov26m_FireAndSmoke/weights/best.pt")

# 2. Jalankan validasi
    metrics = model.val()

# 3. Print hasilnya ke layar agar bisa dibaca
    print("================ HASIL VALIDASI ================")
    print(f"Akurasi mAP50-95 (Keseluruhan) : {metrics.box.map * 100:.2f}%")
    print(f"Akurasi mAP50 (Toleransi 50%)   : {metrics.box.map50 * 100:.2f}%")
    print(f"Akurasi mAP75 (Lebih Ketat)     : {metrics.box.map75 * 100:.2f}%")
    print("================================================")
    
if __name__ == "__main__":
    validateModel()
