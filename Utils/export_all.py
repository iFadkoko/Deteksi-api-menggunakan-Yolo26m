"""
===========================================================================
 export_all.py
 Multi-Backend Export Utility for FireGuard AI (YOLOv26m)
===========================================================================
 Mengekspor model PyTorch (.pt) ke berbagai format akselerasi Windows:
   1. ONNX (.onnx)           -> DirectML (NVIDIA/AMD/Intel GPU) & ONNX CPU
   2. OpenVINO IR (.xml/bin) -> Intel CPU / Intel Iris Xe / Arc / AUTO
   3. TensorRT (.engine)     -> NVIDIA GPU (opsional, butuh CUDA + TensorRT)

 Contoh Penggunaan:
   python Utils/export_all.py
   python Utils/export_all.py --weights Models/best.pt --formats onnx openvino
   python Utils/export_all.py --formats onnx tensorrt --half
===========================================================================
"""

import argparse
import shutil
import sys
from pathlib import Path

PROJECT_ROOT = Path(__file__).resolve().parent.parent


def find_default_weights() -> Path:
    candidates = [
        PROJECT_ROOT / "Models" / "best.pt",
        PROJECT_ROOT / "result" / "finetune" / "yolov26m_FireAndSmoke" / "weights" / "best.pt",
        PROJECT_ROOT / "Result" / "finetune" / "yolov26m_FireAndSmoke" / "weights" / "best.pt",
        PROJECT_ROOT / "Models" / "yolo26m.pt",
    ]
    for path in candidates:
        if path.exists():
            return path
    return candidates[1]


def export_onnx(model, weights_path: Path, output_dir: Path, imgsz: int, opset: int, half: bool, simplify: bool) -> bool:
    print(f"\n[ONNX] Mengekspor ke ONNX (static 1x3x{imgsz}x{imgsz}, opset={opset}, simplify={simplify}, half={half})...")
    try:
        exported = model.export(
            format="onnx",
            imgsz=imgsz,
            opset=opset,
            dynamic=False,
            half=half,
            simplify=simplify,
        )
        exported_path = Path(exported)
        dest_path = output_dir / "best.onnx"
        if exported_path.resolve() != dest_path.resolve():
            shutil.copy2(exported_path, dest_path)
        size_mb = dest_path.stat().st_size / (1024 * 1024)
        print(f"[ONNX] OK -> {dest_path} ({size_mb:.2f} MB)")
        return True
    except Exception as exc:
        print(f"[ONNX] GAGAL: {exc}")
        return False


def export_openvino(model, output_dir: Path, imgsz: int, half: bool) -> bool:
    print(f"\n[OpenVINO] Mengekspor ke OpenVINO IR (imgsz={imgsz}, half={half})...")
    try:
        exported = model.export(
            format="openvino",
            imgsz=imgsz,
            dynamic=False,
            half=half,
        )
        exported_dir = Path(exported)
        dest_dir = output_dir / "best_openvino_model"
        if exported_dir.resolve() != dest_dir.resolve():
            if dest_dir.exists():
                shutil.rmtree(dest_dir)
            shutil.copytree(exported_dir, dest_dir)
        xml_path = dest_dir / "best.xml"
        bin_path = dest_dir / "best.bin"
        if not xml_path.exists():
            # Fallback if exported with original stem name
            xml_files = list(dest_dir.glob("*.xml"))
            if xml_files:
                xml_path = xml_files[0]
        total_mb = sum(f.stat().st_size for f in dest_dir.glob("*") if f.is_file()) / (1024 * 1024)
        print(f"[OpenVINO] OK -> {dest_dir} ({total_mb:.2f} MB, xml={xml_path.name})")
        return True
    except Exception as exc:
        print(f"[OpenVINO] GAGAL: {exc}")
        return False


def build_trt_engine_from_onnx(onnx_path: Path, engine_path: Path, half: bool = True, workspace_gb: int = 4) -> bool:
    """Bangun file TensorRT .engine langsung dari .onnx menggunakan Python TensorRT API (tanpa butuh PyTorch CUDA)."""
    import tensorrt as trt  # type: ignore

    logger = trt.Logger(trt.Logger.WARNING)
    builder = trt.Builder(logger)
    # TensorRT 11+ removes EXPLICIT_BATCH (explicit batch is always enabled)
    net_flags = 0
    if hasattr(trt, "NetworkDefinitionCreationFlag") and hasattr(trt.NetworkDefinitionCreationFlag, "EXPLICIT_BATCH"):
        net_flags = 1 << int(trt.NetworkDefinitionCreationFlag.EXPLICIT_BATCH)
    network = builder.create_network(net_flags)
    parser = trt.OnnxParser(network, logger)

    print(f"[TensorRT] TensorRT v{trt.__version__} — mem-parse ONNX: {onnx_path.name}")
    with open(onnx_path, "rb") as f:
        onnx_bytes = f.read()
    if not parser.parse(onnx_bytes):
        for i in range(parser.num_errors):
            print(f"[TensorRT] PARSE ERROR #{i}: {parser.get_error(i)}")
        return False

    config = builder.create_builder_config()
    config.set_memory_pool_limit(trt.MemoryPoolType.WORKSPACE, workspace_gb * (1 << 30))
    has_fp16 = getattr(builder, "platform_has_fast_fp16", True)
    if half and has_fp16 and hasattr(trt.BuilderFlag, "FP16"):
        config.set_flag(trt.BuilderFlag.FP16)
        print("[TensorRT] FP16 mode AKTIF")
    elif half:
        print("[TensorRT] Peringatan: membangun dengan presisi default (FP16 flag/hardware tidak tersedia).")

    for i in range(network.num_inputs):
        inp = network.get_input(i)
        print(f"[TensorRT]   Input {i}: {inp.name} shape={tuple(inp.shape)} dtype={inp.dtype}")
    for i in range(network.num_outputs):
        out = network.get_output(i)
        print(f"[TensorRT]   Output {i}: {out.name} shape={tuple(out.shape)} dtype={out.dtype}")

    print("[TensorRT] Membangun serialized engine (bisa memakan 1–3 menit)...")
    serialized = builder.build_serialized_network(network, config)
    if serialized is None:
        print("[TensorRT] GAGAL: build_serialized_network mengembalikan None.")
        return False

    engine_path.parent.mkdir(parents=True, exist_ok=True)
    with open(engine_path, "wb") as f:
        f.write(serialized)

    size_mb = engine_path.stat().st_size / (1024 * 1024)
    print(f"[TensorRT] OK -> {engine_path} ({size_mb:.2f} MB)")
    return True


def export_tensorrt(model, output_dir: Path, imgsz: int, half: bool, workspace: int) -> bool:
    print(f"\n[TensorRT] Mengecek ketersediaan TensorRT...")
    try:
        import tensorrt as trt  # type: ignore

        onnx_candidate = output_dir / "best.onnx"
        dest_path = output_dir / "best.engine"

        # Jalur 1 (cepat & tidak wajib PyTorch CUDA): bangun langsung dari ONNX menggunakan TensorRT Builder API
        if onnx_candidate.exists():
            print(f"[TensorRT] Menggunakan ONNX yang sudah tersedia: {onnx_candidate}")
            return build_trt_engine_from_onnx(onnx_candidate, dest_path, half=half, workspace_gb=workspace)

        # Jalur 2: ekspor lewat Ultralytics jika PyTorch CUDA tersedia
        import torch
        if not torch.cuda.is_available():
            print("[TensorRT] File best.onnx belum ada — mengekspor ONNX sementara terlebih dahulu...")
            ok_onnx = export_onnx(model, Path("."), output_dir, imgsz, 17, False, True)
            if not ok_onnx or not onnx_candidate.exists():
                return False
            return build_trt_engine_from_onnx(onnx_candidate, dest_path, half=half, workspace_gb=workspace)

        print(f"[TensorRT] Terdeteksi TensorRT v{trt.__version__} + GPU {torch.cuda.get_device_name(0)}")
        exported = model.export(
            format="engine",
            imgsz=imgsz,
            half=half,
            dynamic=False,
            simplify=True,
            workspace=workspace,
        )
        exported_path = Path(exported)
        if exported_path.resolve() != dest_path.resolve():
            shutil.copy2(exported_path, dest_path)
        size_mb = dest_path.stat().st_size / (1024 * 1024)
        print(f"[TensorRT] OK -> {dest_path} ({size_mb:.2f} MB)")
        return True
    except ImportError:
        print("[TensorRT] DILEWATI: Paket Python 'tensorrt' belum terinstall.")
        print("           Alternatif runtime di FireGuard AI C#:")
        print("           - DirectML (ONNX) otomatis mengakselerasi GPU NVIDIA tanpa TensorRT SDK.")
        print("           - Untuk membangun TensorRT engine di PC NVIDIA:")
        print("               pip install tensorrt-cu13==11.0.0.114")
        print("               python Utils/export_all.py --formats onnx tensorrt --half")
        return False
    except Exception as exc:
        print(f"[TensorRT] GAGAL: {exc}")
        return False


def main():
    parser = argparse.ArgumentParser(
        description="FireGuard AI — Ekspor Model YOLOv26m ke ONNX, OpenVINO, dan TensorRT"
    )
    parser.add_argument(
        "--weights",
        type=Path,
        default=find_default_weights(),
        help="Path ke file bobot PyTorch (.pt)",
    )
    parser.add_argument(
        "--output-dir",
        type=Path,
        default=PROJECT_ROOT / "Models",
        help="Direktori tujuan file hasil ekspor (default: Models/)",
    )
    parser.add_argument("--imgsz", type=int, default=640, help="Resolusi input (default: 640)")
    parser.add_argument("--opset", type=int, default=17, help="ONNX opset version (default: 17)")
    parser.add_argument(
        "--formats",
        nargs="+",
        choices=["onnx", "openvino", "tensorrt"],
        default=["onnx", "openvino", "tensorrt"],
        help="Daftar format target yang diekspor",
    )
    parser.add_argument("--half", action="store_true", help="Gunakan presisi FP16 bila didukung")
    parser.add_argument("--no-simplify", action="store_true", help="Nonaktifkan ONNX graph simplification")
    parser.add_argument("--workspace", type=int, default=4, help="Workspace TensorRT dalam GB (default: 4)")
    args = parser.parse_args()

    weights_path: Path = args.weights.resolve()
    output_dir: Path = args.output_dir.resolve()
    output_dir.mkdir(parents=True, exist_ok=True)

    if not weights_path.exists():
        print(f"ERROR: File model tidak ditemukan: {weights_path}")
        sys.exit(1)

    print("=" * 68)
    print(" FireGuard AI — Multi-Backend Model Exporter")
    print("=" * 68)
    print(f" Source Weights : {weights_path}")
    print(f" Output Dir     : {output_dir}")
    print(f" Image Size     : {args.imgsz}x{args.imgsz}")
    print(f" Formats        : {', '.join(args.formats)}")
    print(f" FP16 (half)    : {args.half}")
    print("=" * 68)

    from ultralytics import YOLO

    model = YOLO(str(weights_path))
    summary = {}

    if "onnx" in args.formats:
        summary["onnx"] = export_onnx(
            model, weights_path, output_dir, args.imgsz, args.opset, args.half, not args.no_simplify
        )
    if "openvino" in args.formats:
        summary["openvino"] = export_openvino(model, output_dir, args.imgsz, args.half)
    if "tensorrt" in args.formats:
        summary["tensorrt"] = export_tensorrt(model, output_dir, args.imgsz, args.half, args.workspace)

    print("\n" + "=" * 68)
    print(" Ringkasan Ekspor")
    print("=" * 68)
    for fmt, ok in summary.items():
        status = "BERHASIL" if ok else "DILEWATI / GAGAL"
        print(f"  - {fmt.upper():10s}: {status}")
    print("=" * 68)


if __name__ == "__main__":
    main()
