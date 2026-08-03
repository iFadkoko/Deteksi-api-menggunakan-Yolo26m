from pathlib import Path
from ultralytics import YOLO

PROJECT_ROOT = Path(__file__).resolve().parent.parent

# Gunakan model di folder Models/ jika ada, jika tidak gunakan fallback hasil training
best_in_models = PROJECT_ROOT / "Models" / "best.pt"
best_in_results = PROJECT_ROOT / "Result" / "finetune" / "yolov26m_FireAndSmoke" / "weights" / "best.pt"

if best_in_models.exists():
    model_path = str(best_in_models)
elif best_in_results.exists():
    model_path = str(best_in_results)
else:
    model_path = str(best_in_models)

print(f"Memuat model untuk diekspor: {model_path}")
model = YOLO(model_path)

# Ekspor ke OpenVINO (output disimpan satu folder dengan model asal)
model.export(format="openvino", half=True) 

print("Model berhasil diekspor ke format OpenVINO!")
