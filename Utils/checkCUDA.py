import torch
print("APAKAH CUDA TERSEDIA?", torch.cuda.is_available())
print("JUMLAH GPU:", torch.cuda.device_count())
