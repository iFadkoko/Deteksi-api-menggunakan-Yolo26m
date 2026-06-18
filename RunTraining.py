import os
from ultralytics import YOLO

dataYAML = 'dataset.yaml'
baseModel = 'yolo26m.pt'

def trainModel():
    print("====== Memulai pelatihan model ======")
    model = YOLO(baseModel)
    
    # Menjalankan proses training
    result = model.train(
        data=dataYAML,
        epochs=10, 
        batch=16, 
        imgsz=640, 
        
        # --- PARAMETER KONTROL FILE HASIL TRAINING ---
        # 1. project: Menentukan nama folder utama penyimpanan hasil training
        project='result/finetune',  # Diubah ke 'result' agar konsisten dengan folder kamu
        
        # 2. name: Menentukan nama folder spesifik untuk run training ini
        name='yolov26m_FireAndSmoke', 
        
        # 3. exist_ok: Jika True, akan menimpa folder jika sudah ada (mencegah yolov26m_FireAndSmoke2, dst.)
        exist_ok=True, 
        
        # 4. save: Jika True (default), menyimpan file bobot model (.pt)
        save=True,
        
        # 5. save_period: Mengatur penyimpanan checkpoint setiap X epoch (-1 artinya hanya menyimpan best & last)
        save_period=-1,
        
        # 6. plots: Jika True (default), akan menyimpan grafik hasil training (loss, mAP, dll.)
        plots=True,
        
        device=0,
        model=baseModel,
        task='detect'
    )
    
    print("====== Pelatihan model selesai ======")
    
    # Mengambil path penyimpanan secara dinamis dari model trainer
    save_dir = model.trainer.save_dir
    best_model_path = os.path.join(save_dir, 'weights', 'best.pt')
    last_model_path = os.path.join(save_dir, 'weights', 'last.pt')
    
    print(f"Folder hasil training: {save_dir}")
    print(f"Model Terbaik (Best): {best_model_path}")
    print(f"Model Terakhir (Last): {last_model_path}")
    
    return result

if __name__ == "__main__":
    trainModel()