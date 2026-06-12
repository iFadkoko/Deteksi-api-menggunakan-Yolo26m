import os 

print(f"Lokasi Sekarang: {os.getcwd()}")
target_path = os.path.join(os.getcwd(), 'file')
isi_folder = os.listdir(target_path)
print(f"Isi Folder: {isi_folder}")
