from ultralytics import YOLO

model = YOLO("result/finetune/yolov26m_FireAndSmoke/weights/best.pt")

model.export(format="openvino") 

print("Model berhasil diekspor ke format OpenVINO!")