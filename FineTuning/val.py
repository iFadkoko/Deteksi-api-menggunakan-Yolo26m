from pathlib import Path
from ultralytics import YOLO

PROJECT_ROOT = Path(__file__).resolve().parent.parent

def validateModel():
    # Gunakan model di folder Models/ jika ada, jika tidak gunakan fallback hasil training
    best_in_models = PROJECT_ROOT / "Models" / "best.pt"
    best_in_results = r"C:\Coding\TA\TUGAS AKHIR FINAL FORM\Fire-and-Smoke-YOLO26m\result\HUB\best.pt"
    
    if best_in_models.exists():
        model_path = str(best_in_models)
    elif best_in_results.exists():
        model_path = str(best_in_results)
    else:
        model_path = str(best_in_models)

    print(f"Memuat model dari: {model_path}")
    model = YOLO(model_path)

    # Lokasi penyimpanan luaran hasil validasi
    output_dir = PROJECT_ROOT / "Result" / "validation"

    # Evaluasi model dengan mengaktifkan generasi plot grafik & confusion matrix
    metrics = model.val(
        plots=True,          # Menggenerasi Confusion Matrix, PR Curve, F1 Curve, dll.
        save_json=True,      # Menyimpan ringkasan evaluasi ke file JSON
        project=str(output_dir.parent),
        name=output_dir.name,
        exist_ok=True        # Menimpa folder jika sudah ada tanpa membuat folder baru (val2, val3, dst.)
    )

    # -------------------------------------------------------------
    # 1. METRIK KESELURAHAN (OVERALL METRICS)
    # -------------------------------------------------------------
    mp = metrics.box.mp * 100        # Mean Precision
    mr = metrics.box.mr * 100        # Mean Recall
    map50 = metrics.box.map50 * 100  # mAP@50
    map75 = metrics.box.map75 * 100  # mAP@75
    map_all = metrics.box.map * 100  # mAP@50-95
    
    # Kalkulasi F1-Score rata-rata
    f1_mean = (2 * mp * mr) / (mp + mr + 1e-16)

    print("\n=================== HASIL VALIDASI KESELURUHAN ===================")
    print(f" Mean Precision (P)      : {mp:.2f}%")
    print(f" Mean Recall (R)         : {mr:.2f}%")
    print(f" Mean F1-Score           : {f1_mean:.2f}%")
    print(f" Akurasi mAP50           : {map50:.2f}%")
    print(f" Akurasi mAP75           : {map75:.2f}%")
    print(f" Akurasi mAP50-95        : {map_all:.2f}%")
    print("==================================================================")

    # -------------------------------------------------------------
    # 2. METRIK RINCIAN PER KELAS (PER-CLASS BREAKDOWN)
    # -------------------------------------------------------------
    print("\n======================= METRIK PER KELAS =========================")
    print(f"{'Class Name':<15} | {'Precision':<10} | {'Recall':<10} | {'F1-Score':<10} | {'mAP50':<10} | {'mAP50-95':<10}")
    print("-" * 78)

    class_names = metrics.names
    p_per_class = metrics.box.p * 100
    r_per_class = metrics.box.r * 100
    ap50_per_class = metrics.box.ap50 * 100
    ap_per_class = metrics.box.ap * 100

    for idx, name in class_names.items():
        p = p_per_class[idx]
        r = r_per_class[idx]
        f1 = (2 * p * r) / (p + r + 1e-16)
        ap50 = ap50_per_class[idx]
        ap = ap_per_class[idx]
        print(f"{name:<15} | {p:>9.2f}% | {r:>9.2f}% | {f1:>9.2f}% | {ap50:>9.2f}% | {ap:>9.2f}%")

    print("==================================================================")
    print(f"\n[INFO] Seluruh file grafik artifacts (Confusion Matrix, PR Curve, dll) tersimpan di:")
    print(f"       -> {metrics.save_dir}\n")

if __name__ == "__main__":
    validateModel()