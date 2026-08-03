
# Copyright (C) 2026 [Muhamad Fadli Firdaus]
# This program is free software: you can redistribute it and/or modify
# it under the terms of the GNU Affero General Public License as
# published by the Free Software Foundation, either version 3 of the
# License, or (at your option) any later version.

import os
import shutil
from pathlib import Path
from ultralytics import YOLO

PROJECT_ROOT = Path(__file__).resolve().parent.parent

dataYAML = str(PROJECT_ROOT / 'dataset.yaml')
baseModel = str(PROJECT_ROOT / 'Models' / 'yolo26m.pt')

def trainModel():
    print("====== Memulai pelatihan model ======")
    model = YOLO(baseModel)
    
    project_dir = str(PROJECT_ROOT / 'Result' / 'finetune')
    run_name = 'yolov26m_FireAndSmoke'
    
    result = model.train(
        data=dataYAML,
        epochs=35, 
        batch=-1, 
        imgsz=640, 
        project=project_dir,
        name=run_name, 
        save=True,
        save_period=-1,
        plots=True,
        device=0,
        task='detect'
    )
    
    print("====== Pelatihan model selesai ======")
    save_dir = model.trainer.save_dir
    best_model_path = os.path.join(save_dir, 'weights', 'best.pt')
    last_model_path = os.path.join(save_dir, 'weights', 'last.pt')
    
    # Salin model terbaik ke folder models/ untuk deployment/inferensi langsung
    try:
        target_best_path = PROJECT_ROOT / 'Models' / 'best.pt'
        shutil.copy2(best_model_path, target_best_path)
        print(f"✓ Model terbaik disalin ke: {target_best_path}")
    except Exception as e:
        print(f"⚠ Gagal menyalin best.pt ke folder models: {e}")
        
    print(f"Folder hasil training: {save_dir}")
    print(f"Model Terbaik (Best): {best_model_path}")
    print(f"Model Terakhir (Last): {last_model_path}")
    
    return result

if __name__ == "__main__":
    trainModel()

