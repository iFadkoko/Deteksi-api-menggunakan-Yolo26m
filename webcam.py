import cv2
from ultralytics import YOLO

loaded_model = "result/finetune/yolov26m_FireAndSmoke/weights/best.pt"
model = YOLO(loaded_model)
cap = cv2.VideoCapture(0)
while True:
    ret, frame = cap.read()
    if not ret:
        break
    
    results = model.predict(frame, conf=0.35, imgsz=640, verbose=False, device='cuda:0')
    
    annotated_frame = results[0].plot()
    
    cv2.imshow('Webcam YOLO Detection', annotated_frame)
    
    if cv2.waitKey(1) & 0xFF == ord('q'):
        break

cap.release()
cv2.destroyAllWindows()