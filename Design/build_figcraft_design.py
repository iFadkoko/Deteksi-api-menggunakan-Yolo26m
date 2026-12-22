"""
Generates Design/generate_design.json for FigCraft CLI to build
Design/FireGuard_UI_Design.figcraft with 4 polished 1440x900 dark-mode frames:
  1. 01_Dashboard_NVIDIA_Green   (NVIDIA RTX 2060 SUPER · #76B900)
  2. 02_Dashboard_AMD_Red        (AMD Radeon / Ryzen · #ED1C24 · Fire Alert Active)
  3. 03_Dashboard_Intel_Blue     (Intel Iris Xe / OpenVINO · #0071C5)
  4. 04_Hardware_Engine_Settings (Multi-Backend & Hardware Matrix)
"""

import json
from pathlib import Path

ROOT = Path(__file__).resolve().parent
OUT_JSON = ROOT / "generate_design.json"

BG_BASE = "#0B0D11"
BG_SURFACE = "#12161D"
BG_ELEVATED = "#1A202B"
BG_INPUT = "#0E1218"
BORDER = "#262F3F"
TEXT_PRIMARY = "#F3F4F6"
TEXT_SECONDARY = "#9CA3AF"
TEXT_MUTED = "#6B7280"

CLS_FIRE = "#FF3B30"
CLS_SMOKE = "#A855F7"
CLS_LIGHT = "#FACC15"
CLS_NONFIRE = "#38BDF8"


def rect(name, x, y, w, h, fill=None, stroke=None, stroke_w=1, radius=8, opacity=1.0, children=None):
    props = {"cornerRadius": radius}
    if fill is not None:
        props["fill"] = fill
    else:
        props["fill"] = "none"
    if stroke is not None:
        props["stroke"] = stroke
        props["strokeWeight"] = stroke_w
    if opacity < 1.0:
        props["opacity"] = opacity
    node = {
        "type": "rectangle",
        "name": name,
        "x": x,
        "y": y,
        "width": w,
        "height": h,
        "props": props,
    }
    if children:
        node["type"] = "frame"
        node["children"] = children
    return node


def frame(name, x, y, w, h, fill=BG_SURFACE, stroke=None, stroke_w=1, radius=10, children=None):
    props = {"cornerRadius": radius, "fill": fill if fill else "none"}
    if stroke:
        props["stroke"] = stroke
        props["strokeWeight"] = stroke_w
    return {
        "type": "frame",
        "name": name,
        "x": x,
        "y": y,
        "width": w,
        "height": h,
        "props": props,
        "children": children or [],
    }


def text(content, x, y, size=13, color=TEXT_PRIMARY, weight=400, width=None, name=None, align="left"):
    props = {
        "fontFamily": "Inter",
        "fontSize": size,
        "fontWeight": weight,
        "fill": color,
        "textAlign": align,
    }
    if width is not None:
        props["textAutoResize"] = "height"
    node = {
        "type": "text",
        "name": name or content[:28],
        "text": content,
        "x": x,
        "y": y,
        "props": props,
    }
    if width is not None:
        node["width"] = width
    return node


def ellipse(name, x, y, w, h, fill, stroke=None, stroke_w=0):
    props = {"fill": fill}
    if stroke:
        props["stroke"] = stroke
        props["strokeWeight"] = stroke_w
    return {
        "type": "ellipse",
        "name": name,
        "x": x,
        "y": y,
        "width": w,
        "height": h,
        "props": props,
    }


def build_header(accent, accent_bright, accent_dim, hw_label, active_tab="monitor"):
    tabs = [
        ("Live Monitor", "monitor", 0, 118),
        ("Hardware & Engine", "hardware", 126, 152),
        ("Event Logs", "logs", 286, 108),
    ]
    tab_nodes = []
    for label, key, tx, tw in tabs:
        is_active = key == active_tab
        tab_nodes.append(
            frame(
                f"Tab_{key}",
                tx,
                0,
                tw,
                34,
                fill=accent_dim if is_active else "none",
                stroke=accent if is_active else None,
                stroke_w=1,
                radius=7,
                children=[
                    text(
                        label,
                        12,
                        9,
                        size=12.5,
                        color=accent_bright if is_active else TEXT_SECONDARY,
                        weight=600 if is_active else 500,
                    )
                ],
            )
        )

    theme_pills = [
        ("Auto", 0, 50, False, accent),
        ("NV", 54, 42, accent == "#76B900", "#76B900"),
        ("AMD", 100, 48, accent == "#ED1C24", "#ED1C24"),
        ("INT", 152, 44, accent == "#0071C5", "#0071C5"),
    ]
    pill_nodes = []
    for plabel, px, pw, active, pcolor in theme_pills:
        pill_nodes.append(
            frame(
                f"Theme_{plabel}",
                px,
                4,
                pw,
                26,
                fill=pcolor if active else BG_ELEVATED,
                stroke=pcolor if active else BORDER,
                stroke_w=1,
                radius=6,
                children=[
                    text(plabel, 0, 5, size=11, color="#0B0D11" if active and pcolor == "#76B900" else "#FFFFFF" if active else TEXT_SECONDARY, weight=700 if active else 500, width=pw, align="center")
                ],
            )
        )

    return frame(
        "HeaderBar",
        0,
        0,
        1440,
        64,
        fill=BG_SURFACE,
        stroke=BORDER,
        stroke_w=1,
        radius=0,
        children=[
            # Top accent laser line
            rect("AccentTopLine", 0, 0, 1440, 2, fill=accent, radius=0),
            # Logo badge
            frame(
                "LogoBadge",
                20,
                14,
                36,
                36,
                fill=accent_dim,
                stroke=accent,
                stroke_w=1.5,
                radius=9,
                children=[
                    ellipse("FlameOuter", 10, 7, 16, 22, fill=CLS_FIRE),
                    ellipse("FlameInner", 13, 13, 10, 14, fill="#FACC15"),
                ],
            ),
            text("FireGuard AI", 66, 15, size=17, weight=700, color=TEXT_PRIMARY),
            text("YOLOv26m  •  Multi-Backend Detection", 66, 36, size=10.5, weight=500, color=TEXT_SECONDARY),
            # Nav Tabs
            frame("NavTabs", 440, 15, 400, 34, fill="none", radius=0, children=tab_nodes),
            # Theme Quick Switcher
            frame("ThemeSwitcher", 880, 15, 200, 34, fill=BG_INPUT, stroke=BORDER, stroke_w=1, radius=8, children=pill_nodes),
            # Hardware Pill
            frame(
                "HardwarePill",
                1096,
                15,
                324,
                34,
                fill=accent_dim,
                stroke=accent,
                stroke_w=1,
                radius=17,
                children=[
                    ellipse("StatusDot", 12, 12, 10, 10, fill=accent_bright),
                    text(hw_label, 30, 9, size=11.5, color=accent_bright, weight=600),
                ],
            ),
        ],
    )


def build_kpi_card(x, y, w, h, label, value, sub, value_color=TEXT_PRIMARY, accent_bar=None):
    children = [
        text(label, 14, 12, size=10.5, color=TEXT_SECONDARY, weight=600),
        text(value, 14, 30, size=24, color=value_color, weight=700),
        text(sub, 14, 62, size=10.5, color=TEXT_MUTED, weight=500),
    ]
    if accent_bar:
        children.append(rect("AccentBar", 0, 0, 3, h, fill=accent_bar, radius=1))
    return frame(f"KPI_{label}", x, y, w, h, fill=BG_ELEVATED, stroke=BORDER, stroke_w=1, radius=10, children=children)


def build_slider_row(x, y, w, label, value_text, pct, accent):
    track_w = w - 28
    fill_w = max(8, int(track_w * pct))
    return frame(
        f"Slider_{label}",
        x,
        y,
        w,
        46,
        fill="none",
        radius=0,
        children=[
            text(label, 14, 2, size=11.5, color=TEXT_SECONDARY, weight=500),
            text(value_text, w - 74, 2, size=11.5, color=accent, weight=700, width=60, align="right"),
            rect("TrackBg", 14, 28, track_w, 6, fill=BG_INPUT, stroke=BORDER, stroke_w=1, radius=3),
            rect("TrackFill", 14, 28, fill_w, 6, fill=accent, radius=3),
            ellipse("Thumb", 14 + fill_w - 7, 24, 14, 14, fill="#FFFFFF", stroke=accent, stroke_w=2),
        ],
    )


def build_class_chip(x, y, w, label, color, enabled=True):
    return frame(
        f"Chip_{label}",
        x,
        y,
        w,
        32,
        fill=BG_INPUT if enabled else BG_BASE,
        stroke=color if enabled else BORDER,
        stroke_w=1.2 if enabled else 1,
        radius=7,
        children=[
            ellipse("Dot", 10, 11, 10, 10, fill=color if enabled else TEXT_MUTED),
            text(label, 26, 8, size=11.5, color=TEXT_PRIMARY if enabled else TEXT_MUTED, weight=600),
        ],
    )


def build_dashboard_frame(name, fx, fy, accent, accent_bright, accent_dim, hw_label, backend_name, fps_val, inf_val, alert_active=False):
    # Viewport mock detections
    viewport_children = [
        # Subtle grid / surveillance scene simulation
        rect("SceneFloor", 0, 390, 990, 210, fill="#151922", radius=0),
        rect("SceneWall", 0, 0, 990, 390, fill="#10141C", radius=0),
        # Stylized warehouse racks / structure silhouette
        rect("RackLeft", 50, 120, 150, 290, fill="#171D28", stroke="#242E40", stroke_w=1, radius=2),
        rect("RackRight", 790, 90, 150, 320, fill="#171D28", stroke="#242E40", stroke_w=1, radius=2),
        rect("PalletBase", 320, 380, 230, 48, fill="#2A2018", stroke="#3E2D1F", stroke_w=1, radius=3),
        # Fire glow & flames
        ellipse("SmokeCloud1", 340, 115, 220, 150, fill="#262A33"),
        ellipse("SmokeCloud2", 420, 80, 190, 120, fill="#1E222B"),
        ellipse("FireGlow", 315, 235, 220, 185, fill="#5C1D0C"),
        ellipse("FireMid", 365, 265, 130, 135, fill="#E84915"),
        ellipse("FireCore", 395, 310, 72, 82, fill="#FFB020"),
        # Bounding Box 1: FIRE
        rect("Box_Fire", 345, 250, 170, 160, fill="none", stroke=CLS_FIRE, stroke_w=2.5, radius=4),
        frame("Lbl_Fire", 345, 226, 98, 24, fill=CLS_FIRE, radius=4, children=[
            text("fire  94%", 8, 4, size=11.5, color="#FFFFFF", weight=700),
        ]),
        # Bounding Box 2: SMOKE
        rect("Box_Smoke", 320, 74, 300, 185, fill="none", stroke=CLS_SMOKE, stroke_w=2, radius=4),
        frame("Lbl_Smoke", 320, 50, 116, 24, fill=CLS_SMOKE, radius=4, children=[
            text("smoke  87%", 8, 4, size=11.5, color="#FFFFFF", weight=700),
        ]),
        # Bounding Box 3: LIGHT (false-positive differentiation)
        rect("LightFixture", 720, 44, 52, 22, fill="#FFF6C2", radius=4),
        rect("Box_Light", 708, 36, 76, 38, fill="none", stroke=CLS_LIGHT, stroke_w=1.8, radius=4),
        frame("Lbl_Light", 708, 76, 86, 22, fill=CLS_LIGHT, radius=4, children=[
            text("light  81%", 7, 3, size=10.5, color="#111827", weight=700),
        ]),
        # Live HUD top-left
        frame(
            "ViewportHUD",
            16,
            16,
            238,
            88,
            fill="#0B0D11",
            stroke=accent,
            stroke_w=1,
            radius=8,
            children=[
                text(f"● LIVE  •  {backend_name}", 12, 10, size=11, color=accent_bright, weight=700),
                text(f"{fps_val} FPS", 12, 30, size=22, color=TEXT_PRIMARY, weight=700),
                text(f"Inf: {inf_val} ms  •  640×640", 12, 60, size=11, color=TEXT_SECONDARY, weight=500),
            ],
        ),
        # Source badge top-right
        frame(
            "SourceBadge",
            786,
            16,
            188,
            30,
            fill="#0B0D11",
            stroke=BORDER,
            stroke_w=1,
            radius=15,
            children=[
                text("CAM-01  •  1280×720  •  DShow", 14, 7, size=10.5, color=TEXT_SECONDARY, weight=600),
            ],
        ),
    ]

    if alert_active:
        viewport_children.append(
            frame(
                "FireAlertBanner",
                285,
                16,
                420,
                40,
                fill="#450A0A",
                stroke=CLS_FIRE,
                stroke_w=2,
                radius=8,
                children=[
                    ellipse("AlertDot", 16, 13, 14, 14, fill=CLS_FIRE),
                    text("⚠  FIRE DETECTED  —  HIGH CONFIDENCE (94%)", 40, 11, size=12.5, color="#FEE2E2", weight=700),
                ],
            )
        )

    # Bottom Source Toolbar inside Main Area
    toolbar = frame(
        "SourceToolbar",
        20,
        696,
        990,
        52,
        fill=BG_SURFACE,
        stroke=BORDER,
        stroke_w=1,
        radius=10,
        children=[
            frame("BtnWebcam", 12, 9, 132, 34, fill=accent_dim, stroke=accent, stroke_w=1, radius=7, children=[
                text("●  Webcam 0", 16, 8, size=12, color=accent_bright, weight=600),
            ]),
            frame("BtnVideo", 152, 9, 116, 34, fill=BG_ELEVATED, stroke=BORDER, stroke_w=1, radius=7, children=[
                text("Open Video", 22, 8, size=12, color=TEXT_PRIMARY, weight=500),
            ]),
            frame("BtnImage", 276, 9, 116, 34, fill=BG_ELEVATED, stroke=BORDER, stroke_w=1, radius=7, children=[
                text("Open Image", 22, 8, size=12, color=TEXT_PRIMARY, weight=500),
            ]),
            frame("BtnRtsp", 400, 9, 112, 34, fill=BG_ELEVATED, stroke=BORDER, stroke_w=1, radius=7, children=[
                text("RTSP CCTV", 20, 8, size=12, color=TEXT_PRIMARY, weight=500),
            ]),
            # Right side actions
            frame("BtnSnapshot", 726, 9, 122, 34, fill=BG_ELEVATED, stroke=BORDER, stroke_w=1, radius=7, children=[
                text("Snapshot (S)", 22, 8, size=12, color=TEXT_PRIMARY, weight=600),
            ]),
            frame("BtnStop", 856, 9, 122, 34, fill=accent, stroke=accent_bright, stroke_w=1, radius=7, children=[
                text("Stop Feed", 29, 8, size=12, color="#0B0D11" if accent == "#76B900" else "#FFFFFF", weight=700),
            ]),
        ],
    )

    # Bottom Event Log Strip
    log_strip = frame(
        "EventLogStrip",
        20,
        762,
        1400,
        118,
        fill=BG_SURFACE,
        stroke=BORDER,
        stroke_w=1,
        radius=10,
        children=[
            text("RECENT DETECTION EVENTS", 16, 12, size=10.5, color=TEXT_SECONDARY, weight=700),
            text("Auto-saved to Screenshots/  •  Exportable to CSV", 1110, 12, size=10.5, color=TEXT_MUTED, weight=500),
            rect("LogDivider", 16, 34, 1368, 1, fill=BORDER, radius=0),
            # Row 1
            frame("LogRow1", 16, 42, 1368, 22, fill="none", radius=0, children=[
                text("20:54:12", 0, 3, size=11.5, color=TEXT_MUTED, weight=500),
                rect("TagFire", 84, 2, 60, 18, fill="#3B1214", stroke=CLS_FIRE, stroke_w=1, radius=4),
                text("FIRE", 99, 4, size=10, color=CLS_FIRE, weight=700),
                text("94.2%  •  CAM-01  •  [345, 250, 515, 410]  •  Auto-snapshot saved: fire_20261222_205412.jpg", 160, 3, size=11.5, color=TEXT_PRIMARY, weight=500),
            ]),
            # Row 2
            frame("LogRow2", 16, 68, 1368, 22, fill="none", radius=0, children=[
                text("20:54:11", 0, 3, size=11.5, color=TEXT_MUTED, weight=500),
                rect("TagSmoke", 84, 2, 60, 18, fill="#2A163D", stroke=CLS_SMOKE, stroke_w=1, radius=4),
                text("SMOKE", 93, 4, size=10, color=CLS_SMOKE, weight=700),
                text("87.5%  •  CAM-01  •  [320, 74, 620, 259]   •  Continuous plume tracking active", 160, 3, size=11.5, color=TEXT_SECONDARY, weight=500),
            ]),
            # Row 3
            frame("LogRow3", 16, 94, 1368, 20, fill="none", radius=0, children=[
                text("20:54:08", 0, 2, size=11.5, color=TEXT_MUTED, weight=500),
                rect("TagLight", 84, 1, 60, 18, fill="#332A0B", stroke=CLS_LIGHT, stroke_w=1, radius=4),
                text("LIGHT", 97, 3, size=10, color=CLS_LIGHT, weight=700),
                text("81.0%  •  CAM-01  •  [708, 36, 784, 74]    •  Classified as non-fire light source (ignored)", 160, 2, size=11.5, color=TEXT_MUTED, weight=500),
            ]),
        ],
    )

    # Right Sidebar (Telemetry & Controls)
    sidebar = frame(
        "RightSidebar",
        1026,
        80,
        394,
        668,
        fill=BG_SURFACE,
        stroke=BORDER,
        stroke_w=1,
        radius=12,
        children=[
            text("LIVE TELEMETRY", 18, 16, size=11, color=TEXT_SECONDARY, weight=700),
            build_kpi_card(18, 40, 174, 88, "THROUGHPUT", fps_val, "Frames / second", accent_bright, accent),
            build_kpi_card(202, 40, 174, 88, "INFERENCE TIME", f"{inf_val} ms", backend_name, TEXT_PRIMARY),
            build_kpi_card(18, 140, 174, 84, "FIRE DETECTIONS", "1", "Active alert zone", CLS_FIRE, CLS_FIRE),
            build_kpi_card(202, 140, 174, 84, "SMOKE DETECTIONS", "1", "Rising plume", CLS_SMOKE, CLS_SMOKE),
            rect("Div1", 18, 240, 358, 1, fill=BORDER, radius=0),
            text("INFERENCE PARAMETERS", 18, 256, size=11, color=TEXT_SECONDARY, weight=700),
            # Backend Dropdown mock
            text("Execution Backend", 18, 282, size=11.5, color=TEXT_SECONDARY, weight=500),
            frame("BackendSelect", 18, 304, 358, 38, fill=BG_INPUT, stroke=accent, stroke_w=1, radius=8, children=[
                text(backend_name, 14, 10, size=12.5, color=TEXT_PRIMARY, weight=600),
                text("▾", 332, 9, size=13, color=accent_bright, weight=700),
            ]),
            build_slider_row(4, 356, 386, "Confidence Threshold", "0.35", 0.35, accent),
            build_slider_row(4, 408, 386, "NMS IoU Threshold", "0.45", 0.45, accent),
            # Resolution pills
            text("Input Resolution", 18, 466, size=11.5, color=TEXT_SECONDARY, weight=500),
            frame("Res320", 18, 488, 112, 32, fill=BG_ELEVATED, stroke=BORDER, stroke_w=1, radius=7, children=[
                text("320 × 320", 0, 7, size=11.5, color=TEXT_SECONDARY, weight=500, width=112, align="center"),
            ]),
            frame("Res480", 141, 488, 112, 32, fill=BG_ELEVATED, stroke=BORDER, stroke_w=1, radius=7, children=[
                text("480 × 480", 0, 7, size=11.5, color=TEXT_SECONDARY, weight=500, width=112, align="center"),
            ]),
            frame("Res640", 264, 488, 112, 32, fill=accent_dim, stroke=accent, stroke_w=1.5, radius=7, children=[
                text("640 × 640", 0, 7, size=11.5, color=accent_bright, weight=700, width=112, align="center"),
            ]),
            rect("Div2", 18, 536, 358, 1, fill=BORDER, radius=0),
            text("CLASS FILTERS", 18, 550, size=11, color=TEXT_SECONDARY, weight=700),
            build_class_chip(18, 574, 174, "fire (0)", CLS_FIRE, True),
            build_class_chip(202, 574, 174, "smoke (3)", CLS_SMOKE, True),
            build_class_chip(18, 614, 174, "light (1)", CLS_LIGHT, True),
            build_class_chip(202, 614, 174, "nonfire (2)", CLS_NONFIRE, False),
        ],
    )

    return frame(
        name,
        fx,
        fy,
        1440,
        900,
        fill=BG_BASE,
        radius=0,
        children=[
            build_header(accent, accent_bright, accent_dim, hw_label, active_tab="monitor"),
            frame("ViewportCard", 20, 80, 990, 600, fill="#0D1117", stroke=accent if alert_active else BORDER, stroke_w=1.5 if alert_active else 1, radius=12, children=viewport_children),
            toolbar,
            sidebar,
            log_strip,
        ],
    )


def build_backend_card(x, y, w, h, title, vendor_tag, accent, accent_dim, status_label, status_color, desc, specs):
    return frame(
        f"Backend_{title}",
        x,
        y,
        w,
        h,
        fill=BG_SURFACE,
        stroke=accent if status_label == "ACTIVE" else BORDER,
        stroke_w=2 if status_label == "ACTIVE" else 1,
        radius=12,
        children=[
            rect("TopBar", 0, 0, w, 4, fill=accent, radius=0),
            text(title, 22, 22, size=18, color=TEXT_PRIMARY, weight=700),
            text(vendor_tag, 22, 48, size=11.5, color=accent, weight=600),
            frame("StatusBadge", w - 122, 22, 100, 28, fill=accent_dim if status_label == "ACTIVE" else BG_ELEVATED, stroke=status_color, stroke_w=1, radius=14, children=[
                text(status_label, 0, 6, size=10.5, color=status_color, weight=700, width=100, align="center"),
            ]),
            text(desc, 22, 78, size=12, color=TEXT_SECONDARY, weight=400, width=w - 44),
            rect("CardDiv", 22, 134, w - 44, 1, fill=BORDER, radius=0),
            text(specs, 22, 150, size=11.5, color=TEXT_MUTED, weight=500, width=w - 44),
        ],
    )


def build_hardware_frame(fx, fy):
    accent = "#76B900"
    accent_bright = "#8EE000"
    accent_dim = "#1B2E08"

    return frame(
        "04_Hardware_Engine_Settings",
        fx,
        fy,
        1440,
        900,
        fill=BG_BASE,
        radius=0,
        children=[
            build_header(accent, accent_bright, accent_dim, "NVIDIA RTX 2060 SUPER  •  DirectML", active_tab="hardware"),
            text("Hardware & Inference Engine Matrix", 28, 86, size=24, color=TEXT_PRIMARY, weight=700),
            text("Deteksi otomatis CPU/GPU Windows dan pemilihan akselerator AI multi-platform untuk performa optimal.", 28, 120, size=13, color=TEXT_SECONDARY, weight=400),
            # Detected System Banner
            frame(
                "DetectedHardwareBanner",
                28,
                160,
                1384,
                110,
                fill=BG_SURFACE,
                stroke=BORDER,
                stroke_w=1,
                radius=12,
                children=[
                    text("DETECTED SYSTEM HARDWARE", 22, 16, size=10.5, color=accent_bright, weight=700),
                    frame("SpecGPU", 22, 42, 430, 52, fill=BG_ELEVATED, stroke=BORDER, stroke_w=1, radius=8, children=[
                        text("DISCRETE GPU", 14, 8, size=10, color=TEXT_MUTED, weight=700),
                        text("NVIDIA GeForce RTX 2060 SUPER (8 GB)", 14, 24, size=13.5, color=accent_bright, weight=700),
                    ]),
                    frame("SpecCPU", 472, 42, 430, 52, fill=BG_ELEVATED, stroke=BORDER, stroke_w=1, radius=8, children=[
                        text("PROCESSOR (CPU)", 14, 8, size=10, color=TEXT_MUTED, weight=700),
                        text("AMD Ryzen 3 3300X 4-Core / 8-Thread", 14, 24, size=13.5, color=TEXT_PRIMARY, weight=600),
                    ]),
                    frame("SpecEnv", 922, 42, 440, 52, fill=BG_ELEVATED, stroke=BORDER, stroke_w=1, radius=8, children=[
                        text("RUNTIME & ACCELERATORS", 14, 8, size=10, color=TEXT_MUTED, weight=700),
                        text("DirectML ✓   •   OpenVINO ✓   •   CUDA 13.3 ✓", 14, 24, size=13.5, color=TEXT_PRIMARY, weight=600),
                    ]),
                ],
            ),
            # 2x2 Backend Matrix
            build_backend_card(
                28, 294, 680, 210,
                "ONNX Runtime — DirectML", "UNIVERSAL GPU  •  NVIDIA / AMD / INTEL",
                "#76B900", "#1B2E08", "ACTIVE", "#8EE000",
                "Akselerasi DirectX 12 universal tanpa dependensi CUDA/cuDNN berat. Optimal di laptop & PC Windows dengan GPU NVIDIA, AMD Radeon, maupun Intel Arc/Iris Xe.",
                "Format: best.onnx (FP32 static 1×3×640×640)   •   Auto-fallback ke CPU jika DX12 gagal",
            ),
            build_backend_card(
                732, 294, 680, 210,
                "OpenVINO™ IR Runtime", "INTEL OPTIMIZED  •  CPU / iGPU / AUTO",
                "#0071C5", "#0B1F33", "READY", "#00A2FF",
                "Engine native Intel OpenVINO untuk konsumsi daya rendah di laptop CPU/iGPU (Iris Xe / UHD / Core Ultra). Dilengkapi filter NaN otomatis untuk stabilitas bounding box.",
                "Format: best_openvino_model/best.xml + best.bin   •   Device: CPU / GPU / AUTO",
            ),
            build_backend_card(
                28, 524, 680, 210,
                "NVIDIA TensorRT / CUDA", "NVIDIA DISCRETE GPU  •  HIGH THROUGHPUT",
                "#76B900", "#1B2E08", "OPTIONAL SDK", "#FACC15",
                "Mengaktifkan FP16 engine caching dan latensi ultra-rendah pada GPU NVIDIA RTX/GTX bila provider TensorRT/CUDA terpasang. Tanpa SDK, otomatis fallback ke DirectML GPU.",
                "Format: best.onnx / best.engine   •   Cache: %LocalAppData%/FireGuardAI/trt_cache",
            ),
            build_backend_card(
                732, 524, 680, 210,
                "ONNX Runtime — CPU Multi-Thread", "AMD & INTEL FALLBACK  •  100% PORTABLE",
                "#ED1C24", "#2E0D10", "READY", "#FF5259",
                "Mode kompatibilitas penuh yang berjalan pada semua prosesor Windows x64 tanpa driver GPU khusus. Menggunakan graph optimization level ALL & multi-threading.",
                "Format: best.onnx   •   Optimal pada perangkat tanpa GPU diskrit atau Virtual Machine",
            ),
            # Model Paths Bar
            frame(
                "ModelPathsPanel",
                28,
                754,
                1384,
                118,
                fill=BG_SURFACE,
                stroke=BORDER,
                stroke_w=1,
                radius=12,
                children=[
                    text("MODEL FILE CONFIGURATION", 22, 16, size=10.5, color=TEXT_SECONDARY, weight=700),
                    text("ONNX Model:", 22, 48, size=12, color=TEXT_SECONDARY, weight=600),
                    frame("PathOnnx", 136, 40, 960, 32, fill=BG_INPUT, stroke=BORDER, stroke_w=1, radius=6, children=[
                        text("Models\\best.onnx   (YOLOv26m  •  4 classes: fire, light, nonfire, smoke)", 12, 7, size=11.5, color=TEXT_PRIMARY, weight=500),
                    ]),
                    frame("BrowseOnnx", 1108, 40, 96, 32, fill=BG_ELEVATED, stroke=BORDER, stroke_w=1, radius=6, children=[
                        text("Browse…", 0, 7, size=11.5, color=TEXT_PRIMARY, weight=600, width=96, align="center"),
                    ]),
                    text("OpenVINO IR:", 22, 84, size=12, color=TEXT_SECONDARY, weight=600),
                    frame("PathOV", 136, 76, 960, 32, fill=BG_INPUT, stroke=BORDER, stroke_w=1, radius=6, children=[
                        text("Models\\best_openvino_model\\best.xml   (IR v11  •  dynamic=true)", 12, 7, size=11.5, color=TEXT_PRIMARY, weight=500),
                    ]),
                    frame("BrowseOV", 1108, 76, 96, 32, fill=BG_ELEVATED, stroke=BORDER, stroke_w=1, radius=6, children=[
                        text("Browse…", 0, 7, size=11.5, color=TEXT_PRIMARY, weight=600, width=96, align="center"),
                    ]),
                    frame("BtnReload", 1222, 40, 140, 68, fill=accent, stroke=accent_bright, stroke_w=1, radius=8, children=[
                        text("Apply &\nReload Engine", 0, 17, size=12, color="#0B0D11", weight=700, width=140, align="center"),
                    ]),
                ],
            ),
        ],
    )


def main():
    commands = [
        {
            "command": "node.create",
            "params": build_dashboard_frame(
                "01_Dashboard_NVIDIA_Green",
                0, 0,
                "#76B900", "#8EE000", "#1B2E08",
                "NVIDIA RTX 2060 SUPER  •  DirectML",
                "DirectML (NVIDIA)",
                "48.2", "18.4",
                alert_active=False,
            ),
        },
        {
            "command": "node.create",
            "params": build_dashboard_frame(
                "02_Dashboard_AMD_Red",
                1540, 0,
                "#ED1C24", "#FF4A52", "#301014",
                "AMD Radeon RX  •  DirectML / Red",
                "DirectML (AMD)",
                "39.6", "23.1",
                alert_active=True,
            ),
        },
        {
            "command": "node.create",
            "params": build_dashboard_frame(
                "03_Dashboard_Intel_Blue",
                3080, 0,
                "#0071C5", "#00A2FF", "#0B1F33",
                "Intel Iris Xe  •  OpenVINO IR",
                "OpenVINO (AUTO)",
                "22.4", "41.7",
                alert_active=False,
            ),
        },
        {
            "command": "node.create",
            "params": build_hardware_frame(4620, 0),
        },
    ]

    OUT_JSON.write_text(json.dumps(commands, indent=2), encoding="utf-8")
    print(f"Wrote {OUT_JSON} ({len(commands)} top-level frames)")


if __name__ == "__main__":
    main()
