from ultralytics import YOLO

model = YOLO(r"C:\Coding\TA\TUGAS AKHIR FINAL FORM\Fire-and-Smoke-YOLO26m\result\HUB\yolo26m-75epoch-datasetberbeda\yolo26mfireandsmoke94100epochdiffdata.pt")

model.export(format="openvino", half=True) 

print("Model berhasil diekspor ke format OpenVINO!")