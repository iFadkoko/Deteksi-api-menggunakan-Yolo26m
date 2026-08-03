from pathlib import Path
from ultralytics import YOLO

PROJECT_ROOT = Path(__file__).resolve().parent.parent

def validateModel():
    # Gunakan model di folder Models/ jika ada, jika tidak gunakan fallback hasil training
    best_in_models = PROJECT_ROOT / "Models" / "best.pt"
    best_in_results = PROJECT_ROOT / "Result" / "finetune" / "yolov26m_FireAndSmoke" / "weights" / "best.pt"
    
    if best_in_models.exists():
        model_path = str(best_in_models)
    elif best_in_results.exists():
        model_path = str(best_in_results)
    else:
        model_path = str(best_in_models)

    print(f"Memuat model dari: {model_path}")
    model = YOLO(model_path)

    metrics = model.val()

    print("================ HASIL VALIDASI ================")
    print(f"Akurasi mAP50-95 (Keseluruhan) : {metrics.box.map * 100:.2f}%")
    print(f"Akurasi mAP50 (Toleransi 50%)   : {metrics.box.map50 * 100:.2f}%")
    print(f"Akurasi mAP75 (Lebih Ketat)     : {metrics.box.map75 * 100:.2f}%")
    print("================================================")
    
if __name__ == "__main__":
    validateModel()
