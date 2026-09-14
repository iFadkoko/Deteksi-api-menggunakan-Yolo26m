
# Copyright (C) 2026 [Muhamad Fadli Firdaus]
# This program is free software: you can redistribute it and/or modify
# it under the terms of the GNU Affero General Public License as
# published by the Free Software Foundation, either version 3 of the
# License, or (at your option) any later version.

import os
import shutil
from pathlib import Path
from ultralytics import YOLO


dataYAML = r"C:\Coding\TA\TUGAS AKHIR FINAL FORM\Fire-and-Smoke-YOLO26m\dataset.yaml"
baseModel = r"C:\Coding\TA\TUGAS AKHIR FINAL FORM\Fire-and-Smoke-YOLO26m\Models\yolo26m.pt"

def trainModel():
    print("====== Memulai pelatihan model ======")
    model = YOLO(baseModel)
    
    project_dir = "finetune/yolov26m_FireAndSmoke"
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
        task='detect',
        optimizer='auto'
    )
    
    print("====== Pelatihan model selesai ======")
    save_dir = model.trainer.save_dir
    best_model_path = os.path.join(save_dir, 'weights', 'best.pt')
    last_model_path = os.path.join(save_dir, 'weights', 'last.pt')
    
    print(f"Folder hasil training: {save_dir}")
    print(f"Model Terbaik (Best): {best_model_path}")
    print(f"Model Terakhir (Last): {last_model_path}")
    
    return result

if __name__ == "__main__":
    trainModel()

