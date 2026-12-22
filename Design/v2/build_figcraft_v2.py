"""
FireGuard AI v2 — Industrial FigCraft Design Generator & Exporter
Generates Design/v2/FireGuard_UI_v2.figcraft and exports 5 crisp 1440x900 PNGs
plus FigCraft_v2_Overview.png into Design/v2/exports/.

Strict adherence to Design/v2/DESIGN_SYSTEM_V2.md:
  - cornerRadius: 0 globally (zero rounded cards, zero pill badges, zero glows)
  - Neutral obsidian grays (#050506 -> #1E1E22) + 1px hairline dividers (#242428)
  - Verified host fonts: Segoe UI (UI Sans) + Cascadia Mono (Tabular Telemetry)
  - 12 sharp square-cap / miter-join geometric vector icons
  - 100% clean camera viewports (ZERO HUD/FPS/Active/Idle/Res overlays on video)
  - Real embedded SampleMedia images via FigCraft image.place
  - External multi-segment 3-zone FPS Line Chart (<5 Red, 5-30 Yellow, >=30 Green)
"""

from __future__ import annotations

import json
import re
import subprocess
import sys
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parent
REPO_ROOT = ROOT.parent.parent
EXPORTS_DIR = ROOT / "exports"
ASSETS_DIR = ROOT / "assets"
STEP1_JSON = ROOT / "figcraft_v2_step1.json"
STEP2_JSON = ROOT / "figcraft_v2_step2.json"
OUT_FIGCRAFT = ROOT / "FireGuard_UI_v2.figcraft"

FIGCRAFT_CLI = Path(r"D:\program file\figcraft\figcraft-cli.exe")
SAMPLE_FIRE_IMG = REPO_ROOT / "Assets" / "SampleMedia" / "sample_fire_industrial.jpg"
SAMPLE_NOFIRE_IMG = ASSETS_DIR / "sample_nofire_warehouse.jpg"

# ==============================================================================
# DESIGN TOKENS (DESIGN_SYSTEM_V2.md)
# ==============================================================================
BG_MATTE = "#050506"
BG_CANVAS = "#09090B"
BG_CHROME = "#0D0D0F"
BG_PANEL = "#111113"
BG_SURFACE = "#17171A"
BG_ELEVATED = "#1E1E22"
BG_DISABLED = "#0C0C0E"

BORDER_HAIRLINE = "#242428"
BORDER_STRONG = "#34343B"
BORDER_FOCUS = "#52525C"

TEXT_PRIMARY = "#F4F4F5"
TEXT_SECONDARY = "#A1A1AA"
TEXT_MUTED = "#82828C"
TEXT_DISABLED = "#52525B"

ACCENT_NVIDIA = "#76B900"
ACCENT_NVIDIA_DIM = "#162105"
ACCENT_AMD = "#ED1C24"
ACCENT_AMD_DIM = "#26090B"
ACCENT_INTEL = "#0071C5"
ACCENT_INTEL_DIM = "#061829"

SEM_FIRE = "#FF3B30"
SEM_FIRE_DIM = "#2A0B0A"
SEM_SMOKE = "#A855F7"
SEM_SMOKE_DIM = "#1F102E"
SEM_LIGHT = "#F59E0B"
SEM_LIGHT_DIM = "#241A06"
SEM_NONFIRE = "#71717A"
SEM_CLEAR = "#22C55E"
SEM_CLEAR_DIM = "#0A2114"

FPS_CRIT = "#EF4444"
FPS_CRIT_BAND = "#240D0F"
FPS_WARN = "#EAB308"
FPS_WARN_BAND = "#211B09"
FPS_OK = "#22C55E"
FPS_OK_BAND = "#0B2013"

FONT_SANS = "Segoe UI"
FONT_MONO = "Cascadia Mono"


# ==============================================================================
# PRIMITIVE NODE HELPERS (STRICT 0px GEOMETRY)
# ==============================================================================
def rect(
    name: str,
    x: float,
    y: float,
    w: float,
    h: float,
    fill: str | None = None,
    stroke: str | None = None,
    stroke_w: float = 1,
    stroke_sides: tuple[float, float, float, float] | None = None,
    opacity: float = 1.0,
) -> dict:
    props: dict = {"cornerRadius": 0}
    props["fill"] = fill if fill is not None else "none"
    if stroke is not None:
        props["stroke"] = stroke
        if stroke_sides is not None:
            t, r, b, l = stroke_sides
            props["strokeTopWeight"] = t
            props["strokeRightWeight"] = r
            props["strokeBottomWeight"] = b
            props["strokeLeftWeight"] = l
        else:
            props["strokeWeight"] = stroke_w
            props["strokeAlign"] = "inside"
    if opacity < 1.0:
        props["opacity"] = opacity
    return {
        "type": "rectangle",
        "name": name,
        "x": x,
        "y": y,
        "width": w,
        "height": h,
        "props": props,
    }


def frame(
    name: str,
    x: float,
    y: float,
    w: float,
    h: float,
    fill: str | None = BG_PANEL,
    stroke: str | None = None,
    stroke_w: float = 1,
    stroke_sides: tuple[float, float, float, float] | None = None,
    clip: bool = True,
    children: list[dict] | None = None,
) -> dict:
    props: dict = {
        "cornerRadius": 0,
        "fill": fill if fill is not None else "none",
        "clip": clip,
    }
    if stroke is not None:
        props["stroke"] = stroke
        if stroke_sides is not None:
            t, r, b, l = stroke_sides
            props["strokeTopWeight"] = t
            props["strokeRightWeight"] = r
            props["strokeBottomWeight"] = b
            props["strokeLeftWeight"] = l
        else:
            props["strokeWeight"] = stroke_w
            props["strokeAlign"] = "inside"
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


def text(
    content: str,
    x: float,
    y: float,
    size: int = 13,
    color: str = TEXT_PRIMARY,
    weight: int = 400,
    mono: bool = False,
    width: float | None = None,
    align: str = "left",
    letter_spacing: float | None = None,
    line_height: float | None = None,
    name: str | None = None,
) -> dict:
    props: dict = {
        "fontFamily": FONT_MONO if mono else FONT_SANS,
        "fontSize": int(size),
        "fontWeight": weight,
        "fill": color,
        "textAlign": align,
    }
    if mono:
        props["features"] = {"tnum": True}
    if letter_spacing is not None:
        props["letterSpacing"] = letter_spacing
    if line_height is not None:
        props["lineHeight"] = line_height
    if width is not None:
        props["textAutoResize"] = "height"
    node: dict = {
        "type": "text",
        "name": name or content[:28].replace("\n", " "),
        "text": content,
        "x": x,
        "y": y,
        "props": props,
    }
    if width is not None:
        node["width"] = width
    return node


def hline(name: str, x: float, y: float, w: float, color: str = BORDER_HAIRLINE, h: float = 1) -> dict:
    return rect(name, x, y, w, h, fill=color)


def vline(name: str, x: float, y: float, h: float, color: str = BORDER_HAIRLINE, w: float = 1) -> dict:
    return rect(name, x, y, w, h, fill=color)


def polyline(
    name: str,
    x: float,
    y: float,
    points: list[list[float]],
    stroke: str,
    stroke_w: float = 2.0,
    dashes: list[float] | None = None,
    closed: bool = False,
    fill: str = "none",
) -> dict:
    props: dict = {
        "fill": fill,
        "stroke": stroke,
        "strokeWeight": stroke_w,
        "strokeCap": "square",
        "strokeJoin": "miter",
    }
    if dashes:
        props["dashes"] = dashes
    return {
        "type": "vector",
        "name": name,
        "x": x,
        "y": y,
        "points": points,
        "closed": closed,
        "props": props,
    }


# ==============================================================================
# 12-ICON GEOMETRIC VECTOR LIBRARY (24x24 VIEWBOX, SQUARE CAP, MITER JOIN)
# ==============================================================================
ICON_PATHS: dict[str, str] = {
    # 1. monitor-reticle: 4 corner brackets + centered 6x6 crosshair square
    "monitor-reticle": (
        "M 3 8 L 3 3 L 8 3 "
        "M 16 3 L 21 3 L 21 8 "
        "M 21 16 L 21 21 L 16 21 "
        "M 8 21 L 3 21 L 3 16 "
        "M 9 9 L 15 9 L 15 15 L 9 15 Z"
    ),
    # 2. camera-matrix: sharp 18x13 body + viewfinder notch + 6x6 aperture
    "camera-matrix": (
        "M 3 6 L 8 6 L 9 3 L 15 3 L 16 6 L 21 6 L 21 20 L 3 20 Z "
        "M 9 10 L 15 10 L 15 16 L 9 16 Z"
    ),
    # 3. telemetry-wave: L-axes + angular waveform
    "telemetry-wave": (
        "M 3 4 L 3 20 L 21 20 "
        "M 6 16 L 9 14 L 12 7 L 16 13 L 20 6"
    ),
    # 4. hw-chip: 12x12 die + 4x4 core + 8 pins
    "hw-chip": (
        "M 6 6 L 18 6 L 18 18 L 6 18 Z "
        "M 10 10 L 14 10 L 14 14 L 10 14 Z "
        "M 9 3 L 9 6 M 15 3 L 15 6 "
        "M 9 18 L 9 21 M 15 18 L 15 21 "
        "M 3 9 L 6 9 M 3 15 L 6 15 "
        "M 18 9 L 21 9 M 18 15 L 21 15"
    ),
    # 5. settings-sliders: 3 rails + 3 crisp 4x4 square nodes
    "settings-sliders": (
        "M 3 6 L 6 6 M 10 6 L 21 6 M 6 4 L 10 4 L 10 8 L 6 8 Z "
        "M 3 12 L 14 12 M 18 12 L 21 12 M 14 10 L 18 10 L 18 14 L 14 14 Z "
        "M 3 18 L 9 18 M 13 18 L 21 18 M 9 16 L 13 16 L 13 20 L 9 20 Z"
    ),
    # 6. flame-hazard: sharp angular diamond-chevron flame
    "flame-hazard": (
        "M 12 2 L 19 11 L 16 21 L 8 21 L 5 11 Z "
        "M 12 10 L 15 15 L 12 19 L 9 15 Z"
    ),
    # 7. smoke-plume: 3 staggered horizontal stepped hazard bars rising upward
    "smoke-plume": (
        "M 4 19 L 15 19 "
        "M 7 14 L 19 14 "
        "M 5 9 L 17 9 "
        "M 10 4 L 20 4"
    ),
    # 8. power-discharge: sharp lightning bolt polygon
    "power-discharge": "M 13 2 L 5 13 L 11 13 L 10 22 L 19 10 L 13 10 Z",
    # 9. gpu-dedicated: PCIe board + left fin + 2 fan hubs + bottom pins
    "gpu-dedicated": (
        "M 4 6 L 21 6 L 21 17 L 4 17 Z "
        "M 2 4 L 4 4 L 4 20 "
        "M 7 9 L 11 9 L 11 14 L 7 14 Z "
        "M 14 9 L 18 9 L 18 14 L 14 14 Z "
        "M 8 17 L 8 20 M 12 17 L 12 20 M 16 17 L 16 20"
    ),
    # 10. probe-refresh: open square loop + crisp arrowhead
    "probe-refresh": (
        "M 20 11 L 20 19 L 4 19 L 4 5 L 17 5 "
        "M 14 2 L 18 5 L 14 8"
    ),
    # 11. snapshot-shutter: viewfinder frame + aperture + tally dot
    "snapshot-shutter": (
        "M 3 4 L 21 4 L 21 20 L 3 20 Z "
        "M 9 9 L 15 9 L 15 15 L 9 15 Z "
        "M 17 7 L 19 7"
    ),
    # 12. lock-unsupported: sharp padlock + rectangular shackle + diagonal slash
    "lock-unsupported": (
        "M 6 11 L 18 11 L 18 20 L 6 20 Z "
        "M 8 11 L 8 6 L 16 6 L 16 11 "
        "M 3 21 L 21 3"
    ),
    # Utility sharp checkmark
    "check-sharp": "M 4 12 L 9 17 L 20 6",
}


def scale_svg_path(path_str: str, scale: float) -> str:
    def _repl(match: re.Match) -> str:
        val = float(match.group(0)) * scale
        return f"{val:.2f}".rstrip("0").rstrip(".")
    return re.sub(r"-?\d+(?:\.\d+)?", _repl, path_str)


def icon(
    icon_name: str,
    x: float,
    y: float,
    size: float = 20,
    color: str = TEXT_PRIMARY,
    stroke_w: float = 1.75,
    node_name: str | None = None,
) -> dict:
    scaled = scale_svg_path(ICON_PATHS[icon_name], size / 24.0)
    return {
        "type": "vector",
        "name": node_name or f"Icon_{icon_name}",
        "x": x,
        "y": y,
        "path": scaled,
        "closed": False,
        "props": {
            "fill": "none",
            "stroke": color,
            "strokeWeight": stroke_w,
            "strokeCap": "square",
            "strokeJoin": "miter",
        },
    }


def brand_mark(x: float, y: float) -> dict:
    """24x24 sharp industrial reticle + angular hazard flame brand emblem."""
    return frame(
        "BrandMark",
        x,
        y,
        24,
        24,
        fill=BG_SURFACE,
        stroke=BORDER_STRONG,
        stroke_w=1,
        children=[
            icon("flame-hazard", 2, 2, size=20, color=SEM_FIRE, stroke_w=1.8, node_name="BrandFlame"),
        ],
    )


# ==============================================================================
# SHARED SHELL: 220px LEFT SIDEBAR + 40px TOP UTILITY STRIP
# ==============================================================================
def build_sidebar(active_key: str, accent: str = ACCENT_NVIDIA, accent_dim: str = ACCENT_NVIDIA_DIM) -> dict:
    nav_items = [
        ("live", "Live Monitor", "monitor-reticle"),
        ("cameras", "Cameras", "camera-matrix"),
        ("telemetry", "Telemetry", "telemetry-wave"),
        ("hardware", "Hardware", "hw-chip"),
        ("settings", "Settings", "settings-sliders"),
    ]
    children: list[dict] = [
        # Brand Header (h=56)
        brand_mark(16, 16),
        text("FIREGUARD AI", 48, 13, size=13, color=TEXT_PRIMARY, weight=700, letter_spacing=0.8),
        text("V2.0 // YOLO26M", 48, 31, size=10, color=TEXT_MUTED, weight=500, mono=True),
        hline("BrandDivider", 0, 56, 220),
        # Navigation Eyebrow
        text("WORKSPACE", 16, 72, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
    ]

    for idx, (key, label, ic_name) in enumerate(nav_items):
        ry = 94 + idx * 40
        is_active = key == active_key
        row_children: list[dict] = []
        if is_active:
            row_children.append(rect("ActiveRail", 0, 0, 2, 40, fill=accent))
        row_children.append(
            icon(
                ic_name,
                16,
                10,
                size=20,
                color=TEXT_PRIMARY if is_active else TEXT_MUTED,
                stroke_w=1.75,
            )
        )
        row_children.append(
            text(
                label,
                46,
                11,
                size=13,
                color=TEXT_PRIMARY if is_active else TEXT_SECONDARY,
                weight=600 if is_active else 400,
            )
        )
        children.append(
            frame(
                f"Nav_{key}",
                0,
                ry,
                220,
                40,
                fill=BG_SURFACE if is_active else None,
                children=row_children,
            )
        )

    # Bottom System Hardware & Power Footer (y=750..900)
    children.append(hline("FooterTopRule", 0, 750, 220))
    children.append(text("ACTIVE PROFILE", 16, 764, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8))
    children.append(text("RTX 2060 SUPER", 16, 782, size=12, color=TEXT_PRIMARY, weight=600, mono=True))
    children.append(text("dGPU: YES · DirectML", 16, 800, size=10, color=TEXT_MUTED, weight=500, mono=True))
    children.append(text("PWR: AC PERFORMANCE", 16, 818, size=10, color=SEM_CLEAR, weight=600, mono=True))

    # Sharp 4-segment Platform Accent Switcher (x=16, y=848, w=188, h=28)
    segs = [
        ("AUTO", 0, 52, False, BORDER_STRONG, TEXT_SECONDARY),
        ("NV", 52, 44, accent == ACCENT_NVIDIA, ACCENT_NVIDIA, BG_CANVAS),
        ("AMD", 96, 46, accent == ACCENT_AMD, ACCENT_AMD, "#FFFFFF"),
        ("INT", 142, 46, accent == ACCENT_INTEL, ACCENT_INTEL, "#FFFFFF"),
    ]
    seg_nodes = []
    for slabel, sx, sw, sact, scolor, sfg in segs:
        seg_nodes.append(
            frame(
                f"Accent_{slabel}",
                sx,
                0,
                sw,
                28,
                fill=scolor if sact else BG_CANVAS,
                stroke=BORDER_STRONG,
                stroke_sides=(0, 1 if sx + sw < 188 else 0, 0, 0),
                children=[
                    text(
                        slabel,
                        0,
                        7,
                        size=10,
                        color=sfg if sact else TEXT_MUTED,
                        weight=700 if sact else 500,
                        mono=True,
                        width=sw,
                        align="center",
                    )
                ],
            )
        )
    children.append(
        frame(
            "AccentSwitcher",
            16,
            848,
            188,
            28,
            fill=BG_CANVAS,
            stroke=BORDER_STRONG,
            stroke_w=1,
            children=seg_nodes,
        )
    )

    return frame(
        "LeftSidebar",
        0,
        0,
        220,
        900,
        fill=BG_CHROME,
        stroke=BORDER_HAIRLINE,
        stroke_sides=(0, 1, 0, 0),
        children=children,
    )


def build_top_strip(breadcrumb: str, right_nodes: list[dict]) -> dict:
    children = [
        text(breadcrumb, 16, 12, size=12, color=TEXT_SECONDARY, weight=500, mono=True),
    ] + right_nodes
    return frame(
        "TopUtilityStrip",
        220,
        0,
        1220,
        40,
        fill=BG_CHROME,
        stroke=BORDER_HAIRLINE,
        stroke_sides=(0, 0, 1, 0),
        children=children,
    )


# ==============================================================================
# EXTERNAL 3-ZONE REAL-TIME FPS LINE CHART (EXACT THRESHOLD SPLITTING)
# ==============================================================================
def _fps_zone(fps: float) -> str:
    if fps < 5.0:
        return "crit"
    if fps < 30.0:
        return "warn"
    return "ok"


def _split_fps_segments(data: list[tuple[float, float]]) -> list[tuple[str, list[tuple[float, float]]]]:
    """
    Splits (t_norm, fps) points at exact 5.0 and 30.0 threshold crossings so
    Red (<5), Yellow (5-30), and Green (>=30) polyline segments connect seamlessly.
    """
    expanded: list[tuple[float, float]] = [data[0]]
    for i in range(len(data) - 1):
        t0, y0 = data[i]
        t1, y1 = data[i + 1]
        crossings: list[tuple[float, float]] = []
        for thresh in (5.0, 30.0):
            if (y0 < thresh < y1) or (y1 < thresh < y0):
                frac = (thresh - y0) / (y1 - y0)
                crossings.append((t0 + frac * (t1 - t0), thresh))
        crossings.sort(key=lambda p: p[0])
        for cp in crossings:
            expanded.append(cp)
        expanded.append((t1, y1))

    segments: list[tuple[str, list[tuple[float, float]]]] = []
    for i in range(len(expanded) - 1):
        p0, p1 = expanded[i], expanded[i + 1]
        mid_y = (p0[1] + p1[1]) / 2.0
        zone = _fps_zone(mid_y)
        if segments and segments[-1][0] == zone:
            segments[-1][1].append(p1)
        else:
            segments.append((zone, [p0, p1]))
    return segments


def build_fps_plot_nodes(
    x: float,
    y: float,
    w: float,
    h: float,
    data: list[tuple[float, float]],
    show_x_ticks: bool = True,
    compact: bool = False,
) -> list[dict]:
    """Builds the 3-zone FPS plot area with bands, dashed threshold rules, axes & multi-color polylines."""
    max_fps = 60.0

    def fy(fps: float) -> float:
        return h * (1.0 - max(0.0, min(max_fps, fps)) / max_fps)

    y30 = round(fy(30.0), 1)
    y5 = round(fy(5.0), 1)
    y15 = round(fy(15.0), 1)
    y45 = round(fy(45.0), 1)

    zone_colors = {"crit": FPS_CRIT, "warn": FPS_WARN, "ok": FPS_OK}
    plot_children: list[dict] = [
        # 3 Horizontal Threshold Zone Bands
        rect("Band_OK_30_60", 0, 0, w, y30, fill=FPS_OK_BAND),
        rect("Band_WARN_5_30", 0, y30, w, y5 - y30, fill=FPS_WARN_BAND),
        rect("Band_CRIT_0_5", 0, y5, w, h - y5, fill=FPS_CRIT_BAND),
        # Subtle intermediate gridlines (45 & 15)
        hline("Grid45", 0, y45, w, color="#1B2820", h=1),
        hline("Grid15", 0, y15, w, color="#2A2616", h=1),
        # Vertical time gridlines
        vline("VGrid25", round(w * 0.25), 0, h, color="#1C1C20"),
        vline("VGrid50", round(w * 0.50), 0, h, color="#1C1C20"),
        vline("VGrid75", round(w * 0.75), 0, h, color="#1C1C20"),
        # Dashed threshold lines at 30 FPS (Green) and 5 FPS (Red)
        polyline("Thresh30", 0, 0, [[0, y30], [w, y30]], stroke=FPS_OK, stroke_w=1, dashes=[4, 4]),
        polyline("Thresh5", 0, 0, [[0, y5], [w, y5]], stroke=FPS_CRIT, stroke_w=1, dashes=[4, 4]),
    ]

    # Inline right-aligned zone markers inside plot
    if not compact:
        plot_children.extend([
            text("OK >=30 FPS", w - 92, 6, size=10, color=FPS_OK, weight=600, mono=True, width=84, align="right"),
            text("WARN 5-30", w - 92, y30 + 6, size=10, color=FPS_WARN, weight=600, mono=True, width=84, align="right"),
            text("CRIT <5", w - 92, y5 + 0.5, size=10, color=FPS_CRIT, weight=600, mono=True, width=84, align="right"),
        ])
    else:
        plot_children.extend([
            text(">=30", w - 42, 4, size=10, color=FPS_OK, weight=600, mono=True, width=36, align="right"),
            text("5-30", w - 42, y30 + 4, size=10, color=FPS_WARN, weight=600, mono=True, width=36, align="right"),
            text("<5", w - 42, y5, size=10, color=FPS_CRIT, weight=600, mono=True, width=36, align="right"),
        ])

    # Color-segmented polylines
    segments = _split_fps_segments(data)
    for idx, (zone, pts) in enumerate(segments):
        px_pts = [[round(t * w, 1), round(fy(val), 1)] for t, val in pts]
        plot_children.append(
            polyline(
                f"FpsSeg_{idx}_{zone}",
                0,
                0,
                px_pts,
                stroke=zone_colors[zone],
                stroke_w=2.2 if not compact else 2.0,
            )
        )

    # Sharp 6x6 terminal indicator at last point
    last_t, last_fps = data[-1]
    lx = round(last_t * w) - 3
    ly = round(fy(last_fps)) - 3
    plot_children.append(
        rect("LivePoint", max(0, min(w - 6, lx)), max(0, min(h - 6, ly)), 6, 6, fill=zone_colors[_fps_zone(last_fps)])
    )

    nodes: list[dict] = [
        frame("FpsPlotCanvas", x, y, w, h, fill=BG_CANVAS, stroke=BORDER_HAIRLINE, stroke_w=1, children=plot_children)
    ]

    # Y-axis mono ticks (nudge 5 up & 0 down by 2px so 5 and 0 never crowd)
    y_ticks = [(60, 0), (30, y30), (15, y15), (5, y5), (0, h)] if not compact else [(60, 0), (30, y30), (5, y5), (0, h)]
    for val, ty in y_ticks:
        lbl_color = FPS_OK if val == 30 else FPS_CRIT if val == 5 else TEXT_MUTED
        dy_adj = -10 if val == 5 else -3 if val == 0 else -6
        nodes.append(
            text(
                str(val),
                x - 32,
                y + ty + dy_adj,
                size=10,
                color=lbl_color,
                weight=600 if val in (30, 5) else 500,
                mono=True,
                width=26,
                align="right",
            )
        )

    # X-axis mono ticks
    if show_x_ticks:
        x_ticks = [("-60s", 0.0, "left"), ("-45s", 0.25, "center"), ("-30s", 0.5, "center"), ("-15s", 0.75, "center"), ("NOW", 1.0, "right")]
        for lbl, frac, al in x_ticks:
            tx = x + round(w * frac)
            if al == "center":
                tx -= 20
            elif al == "right":
                tx -= 40
            nodes.append(
                text(
                    lbl,
                    tx,
                    y + h + 5,
                    size=10,
                    color=TEXT_PRIMARY if lbl == "NOW" else TEXT_MUTED,
                    weight=600 if lbl == "NOW" else 500,
                    mono=True,
                    width=40,
                    align=al,
                )
            )
    return nodes


# ==============================================================================
# SCREEN 01: 01_FirstRun_Hardware_Wizard (1440x900)
# ==============================================================================
def build_screen_01(fx: float, fy: float) -> dict:
    # Subtle technical grid backdrop
    bg_grid: list[dict] = []
    for gx in range(0, 1441, 60):
        bg_grid.append(vline(f"BgVx_{gx}", gx, 0, 900, color="#121215"))
    for gy in range(0, 901, 60):
        bg_grid.append(hline(f"BgHy_{gy}", 0, gy, 1440, color="#121215"))

    # Left Stepper Rail (w=280, h=660)
    steps = [
        ("01", "HARDWARE PROBE", "CPU · GPU · SDKs probed", "done"),
        ("02", "DEDICATED GPU", "dGPU confirmed: RTX 2060S", "done"),
        ("03", "POWER & DISCHARGE", "Select thermal / FPS policy", "active"),
        ("04", "AUTO-CONFIG ENGINE", "Persist to config.json", "ready"),
    ]
    stepper_children: list[dict] = [
        text("CALIBRATION SEQUENCE", 20, 20, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
    ]
    for idx, (num, title, sub, state) in enumerate(steps):
        sy = 46 + idx * 74
        is_act = state == "active"
        is_done = state == "done"
        sc: list[dict] = []
        if is_act:
            sc.append(rect("StepActiveRail", 0, 0, 2, 74, fill=ACCENT_NVIDIA))
        # Number/Check square
        badge_fill = SEM_CLEAR_DIM if is_done else ACCENT_NVIDIA_DIM if is_act else BG_CANVAS
        badge_stroke = SEM_CLEAR if is_done else ACCENT_NVIDIA if is_act else BORDER_STRONG
        badge_child = (
            [icon("check-sharp", 5, 5, size=14, color=SEM_CLEAR, stroke_w=2.0)]
            if is_done
            else [text(num, 0, 5, size=10, color=ACCENT_NVIDIA if is_act else TEXT_MUTED, weight=700, mono=True, width=24, align="center")]
        )
        sc.append(frame(f"StepBadge_{num}", 20, 16, 24, 24, fill=badge_fill, stroke=badge_stroke, stroke_w=1, children=badge_child))
        sc.append(text(title, 54, 15, size=12, color=TEXT_PRIMARY if (is_act or is_done) else TEXT_SECONDARY, weight=600, mono=True))
        sc.append(text(sub, 54, 34, size=12, color=TEXT_SECONDARY if is_act else TEXT_MUTED, weight=400))
        sc.append(hline(f"StepDiv_{num}", 20, 73, 240))
        stepper_children.append(
            frame(f"StepRow_{num}", 0, sy, 280, 74, fill=BG_SURFACE if is_act else None, children=sc)
        )

    # Persistence policy callout at bottom of stepper
    stepper_children.extend([
        hline("PersistDiv", 0, 540, 280),
        text("FIRST-RUN POLICY", 20, 558, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
        text(
            "Runs once on initial launch.\nSettings persist to config.json and remain editable in Settings.",
            20,
            578,
            size=12,
            color=TEXT_SECONDARY,
            width=240,
            line_height=18,
        ),
    ])

    stepper = frame(
        "WizardStepper",
        0,
        56,
        280,
        660,
        fill=BG_CHROME,
        stroke=BORDER_HAIRLINE,
        stroke_sides=(0, 1, 0, 0),
        children=stepper_children,
    )

    # Right Configuration Stage (w=880, h=660)
    # Section A: Detected Host Hardware (y=0..124)
    sec_a = frame(
        "Section_HardwareProbe",
        0,
        0,
        880,
        124,
        fill=BG_PANEL,
        stroke=BORDER_HAIRLINE,
        stroke_sides=(0, 0, 1, 0),
        children=[
            text("01 // DETECTED HOST HARDWARE", 24, 16, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            frame(
                "ProbeBadge",
                730,
                12,
                126,
                22,
                fill=SEM_CLEAR_DIM,
                stroke=SEM_CLEAR,
                stroke_w=1,
                children=[
                    text("PROBED · 142 MS", 0, 4, size=10, color=SEM_CLEAR, weight=600, mono=True, width=126, align="center"),
                ],
            ),
            frame(
                "HardwareSpecGrid",
                24,
                42,
                832,
                66,
                fill=BG_CANVAS,
                stroke=BORDER_HAIRLINE,
                stroke_w=1,
                children=[
                    # Col 1 CPU
                    text("PROCESSOR (CPU)", 14, 10, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
                    text("AMD Ryzen 3 3300X", 14, 26, size=13, color=TEXT_PRIMARY, weight=600, mono=True),
                    text("4 Cores · 8 Threads · AVX2", 14, 46, size=10, color=TEXT_SECONDARY, mono=True),
                    vline("HwSep1", 272, 0, 66),
                    # Col 2 GPU
                    text("DISCRETE GPU", 286, 10, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
                    text("NVIDIA RTX 2060 SUPER", 286, 26, size=13, color=ACCENT_NVIDIA, weight=600, mono=True),
                    text("8192 MB GDDR6 · Driver 566.36", 286, 46, size=10, color=TEXT_SECONDARY, mono=True),
                    vline("HwSep2", 574, 0, 66),
                    # Col 3 Runtimes
                    text("RUNTIMES AVAILABLE", 588, 10, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
                    text("DirectML · CUDA · OpenVINO", 588, 26, size=12, color=TEXT_PRIMARY, weight=600, mono=True),
                    text("DX12 12_1 · FP16 Capable", 588, 46, size=10, color=SEM_CLEAR, mono=True),
                ],
            ),
        ],
    )

    # Section B: Dedicated GPU Selection (y=124..252)
    sec_b = frame(
        "Section_DedicatedGPU",
        0,
        124,
        880,
        128,
        fill=BG_PANEL,
        stroke=BORDER_HAIRLINE,
        stroke_sides=(0, 0, 1, 0),
        children=[
            text("02 // DEDICATED GPU CONFIRMATION", 24, 16, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            # Option YES (Selected)
            frame(
                "Opt_dGPU_Yes",
                24,
                40,
                410,
                70,
                fill=BG_SURFACE,
                stroke=ACCENT_NVIDIA,
                stroke_w=1,
                children=[
                    rect("YesLeftRail", 0, 0, 3, 70, fill=ACCENT_NVIDIA),
                    icon("gpu-dedicated", 16, 14, size=20, color=ACCENT_NVIDIA, stroke_w=1.75),
                    text("YES — DEDICATED GPU PRESENT", 46, 14, size=13, color=TEXT_PRIMARY, weight=600),
                    text("Prioritize DX12 DirectML / TensorRT GPU acceleration.", 46, 36, size=12, color=TEXT_SECONDARY),
                    frame("YesTag", 332, 12, 66, 20, fill=ACCENT_NVIDIA_DIM, stroke=ACCENT_NVIDIA, stroke_w=1, children=[
                        text("ACTIVE", 0, 3, size=10, color=ACCENT_NVIDIA, weight=700, mono=True, width=66, align="center"),
                    ]),
                ],
            ),
            # Option NO (Unselected)
            frame(
                "Opt_dGPU_No",
                446,
                40,
                410,
                70,
                fill=BG_CHROME,
                stroke=BORDER_HAIRLINE,
                stroke_w=1,
                children=[
                    icon("hw-chip", 16, 14, size=20, color=TEXT_MUTED, stroke_w=1.75),
                    text("NO — INTEGRATED GPU / CPU ONLY", 46, 14, size=13, color=TEXT_SECONDARY, weight=500),
                    text("Use low-overhead OpenVINO IR or multi-thread CPU.", 46, 36, size=12, color=TEXT_MUTED),
                ],
            ),
        ],
    )

    # Section C: Power & Battery Discharge Profile (y=252..452)
    profiles = [
        (
            "AC / MAX PERFORMANCE",
            "SELECTED",
            True,
            ["TARGET: UNLIMITED FPS", "ENGINE: DirectML / TensorRT", "RES CAP: Device Max (Up to 4K)", "POWER: Full GPU Clock · AC Wall"],
        ),
        (
            "BALANCED / HYBRID",
            "30 FPS CAP",
            False,
            ["TARGET: 30 FPS CAP", "ENGINE: DirectML Adaptive", "RES CAP: 1280×720 Optimal", "POWER: Moderate Thermal Load"],
        ),
        (
            "BATTERY / LOW DISCHARGE",
            "15 FPS CAP",
            False,
            ["TARGET: 15 FPS CAP", "ENGINE: OpenVINO / CPU Eco", "RES CAP: 640×480 Low Power", "POWER: Minimum Battery Drain"],
        ),
    ]
    prof_nodes: list[dict] = []
    for idx, (ptitle, ptag, sel, specs) in enumerate(profiles):
        px = 24 + idx * 282
        pw = 268
        pchildren: list[dict] = []
        if sel:
            pchildren.append(rect("ProfTopBar", 0, 0, pw, 2, fill=ACCENT_NVIDIA))
        pchildren.append(icon("power-discharge", 14, 14, size=16, color=ACCENT_NVIDIA if sel else TEXT_MUTED, stroke_w=1.75))
        pchildren.append(text(ptitle, 36, 13, size=12, color=TEXT_PRIMARY if sel else TEXT_SECONDARY, weight=700 if sel else 600, mono=True))
        pchildren.append(
            frame(
                f"ProfTag_{idx}",
                14,
                38,
                84,
                20,
                fill=ACCENT_NVIDIA_DIM if sel else BG_CANVAS,
                stroke=ACCENT_NVIDIA if sel else BORDER_STRONG,
                stroke_w=1,
                children=[
                    text(ptag, 0, 3, size=10, color=ACCENT_NVIDIA if sel else TEXT_MUTED, weight=700, mono=True, width=84, align="center"),
                ],
            )
        )
        for sidx, sline in enumerate(specs):
            pchildren.append(
                text(sline, 14, 68 + sidx * 17, size=10, color=TEXT_PRIMARY if (sel and sidx == 0) else TEXT_SECONDARY if sel else TEXT_MUTED, mono=True)
            )
        prof_nodes.append(
            frame(
                f"PowerProfile_{idx}",
                px,
                40,
                pw,
                142,
                fill=BG_SURFACE if sel else BG_CHROME,
                stroke=ACCENT_NVIDIA if sel else BORDER_HAIRLINE,
                stroke_w=1,
                children=pchildren,
            )
        )

    sec_c = frame(
        "Section_PowerDischarge",
        0,
        252,
        880,
        200,
        fill=BG_PANEL,
        stroke=BORDER_HAIRLINE,
        stroke_sides=(0, 0, 1, 0),
        children=[
            text("03 // POWER & BATTERY DISCHARGE PROFILE", 24, 16, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
        ] + prof_nodes,
    )

    # Section D: Auto-Configured Engine Output Preview (y=452..660)
    kv_left = [
        ("EXECUTION BACKEND", "ONNX DirectML (DX12 GPU)", ACCENT_NVIDIA),
        ("COMPUTE DEVICE", "RTX 2060 SUPER (dGPU Active)", TEXT_PRIMARY),
        ("INPUT TENSOR", "640 × 640 · FP32/FP16 Auto", TEXT_PRIMARY),
    ]
    kv_right = [
        ("FPS CEILING", "UNLIMITED (>=30 FPS Nominal)", SEM_CLEAR),
        ("PLATFORM ACCENT", "NVIDIA GREEN (#76B900) Auto", ACCENT_NVIDIA),
        ("PERSISTENCE", "config.json (firstRunComplete: true)", TEXT_SECONDARY),
    ]
    well_children: list[dict] = [vline("WellMidDiv", 416, 0, 142)]
    for i, (k, v, vc) in enumerate(kv_left):
        ry = 14 + i * 42
        well_children.append(text(k, 16, ry, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8))
        well_children.append(text(v, 16, ry + 16, size=12, color=vc, weight=600, mono=True))
    for i, (k, v, vc) in enumerate(kv_right):
        ry = 14 + i * 42
        well_children.append(text(k, 432, ry, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8))
        well_children.append(text(v, 432, ry + 16, size=12, color=vc, weight=600, mono=True))

    sec_d = frame(
        "Section_AutoConfigOutput",
        0,
        452,
        880,
        208,
        fill=BG_PANEL,
        children=[
            text("04 // AUTO-CONFIGURED ENGINE SUMMARY", 24, 16, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            frame("ConfigSummaryWell", 24, 40, 832, 142, fill=BG_CANVAS, stroke=BORDER_HAIRLINE, stroke_w=1, children=well_children),
        ],
    )

    stage = frame("WizardStage", 280, 56, 880, 660, fill=BG_PANEL, children=[sec_a, sec_b, sec_c, sec_d])

    # Wizard Header & Footer
    w_header = frame(
        "WizardHeader",
        0,
        0,
        1160,
        56,
        fill=BG_CHROME,
        stroke=BORDER_HAIRLINE,
        stroke_sides=(0, 0, 1, 0),
        children=[
            brand_mark(20, 16),
            text("FIREGUARD AI  //  FIRST-RUN HARDWARE & DISCHARGE WIZARD", 56, 18, size=14, color=TEXT_PRIMARY, weight=600),
            text("ONE-TIME SETUP · SAVED TO CONFIG.JSON", 856, 21, size=10, color=TEXT_MUTED, weight=600, mono=True, width=284, align="right"),
        ],
    )
    w_footer = frame(
        "WizardFooter",
        0,
        716,
        1160,
        64,
        fill=BG_CHROME,
        stroke=BORDER_HAIRLINE,
        stroke_sides=(1, 0, 0, 0),
        children=[
            text("All hardware, backend, and discharge settings remain editable anytime under Settings.", 20, 23, size=12, color=TEXT_MUTED),
            frame(
                "BtnRescan",
                708,
                16,
                172,
                32,
                fill=BG_ELEVATED,
                stroke=BORDER_STRONG,
                stroke_w=1,
                children=[
                    icon("probe-refresh", 14, 8, size=16, color=TEXT_PRIMARY, stroke_w=1.75),
                    text("RE-SCAN HARDWARE", 38, 9, size=12, color=TEXT_PRIMARY, weight=600, mono=True),
                ],
            ),
            frame(
                "BtnSaveLaunch",
                892,
                16,
                248,
                32,
                fill=ACCENT_NVIDIA,
                children=[
                    text("SAVE CONFIG & LAUNCH MONITOR ->", 0, 9, size=12, color=BG_CANVAS, weight=700, mono=True, width=248, align="center"),
                ],
            ),
        ],
    )

    wizard_window = frame(
        "FirstRunWizardWindow",
        140,
        60,
        1160,
        780,
        fill=BG_PANEL,
        stroke=BORDER_STRONG,
        stroke_w=1,
        children=[w_header, stepper, stage, w_footer],
    )

    return frame(
        "01_FirstRun_Hardware_Wizard",
        fx,
        fy,
        1440,
        900,
        fill=BG_CANVAS,
        children=bg_grid + [wizard_window],
    )


# ==============================================================================
# SCREEN 02: 02_Live_Monitor_NVIDIA (1440x900)
# ==============================================================================
def build_screen_02(fx: float, fy: float) -> dict:
    # Top Utility Strip (x=220, y=0, w=1220, h=40)
    top_right = [
        frame(
            "TopHwTag",
            786,
            7,
            180,
            26,
            fill=ACCENT_NVIDIA_DIM,
            stroke=ACCENT_NVIDIA,
            stroke_w=1,
            children=[
                text("DIRECTML · RTX 2060S", 0, 6, size=10, color=ACCENT_NVIDIA, weight=700, mono=True, width=180, align="center"),
            ],
        ),
        frame(
            "BtnSnapshot",
            976,
            7,
            122,
            26,
            fill=BG_ELEVATED,
            stroke=BORDER_STRONG,
            stroke_w=1,
            children=[
                icon("snapshot-shutter", 10, 5, size=16, color=TEXT_PRIMARY, stroke_w=1.6),
                text("SNAPSHOT [S]", 32, 6, size=10, color=TEXT_PRIMARY, weight=600, mono=True),
            ],
        ),
        frame(
            "BtnStopFeed",
            1108,
            7,
            96,
            26,
            fill=SEM_FIRE_DIM,
            stroke=SEM_FIRE,
            stroke_w=1,
            children=[
                text("STOP FEED", 0, 6, size=10, color=SEM_FIRE, weight=700, mono=True, width=96, align="center"),
            ],
        ),
    ]
    top_strip = build_top_strip("LIVE MONITOR  //  CAM-01 · LOGITECH C920  //  1280×720 MJPG", top_right)

    # 1. 100% CLEAN Camera Viewport (x=220, y=40, w=860, h=540)
    # ZERO FPS overlay, ZERO Active/Idle badge, ZERO resolution pill inside!
    # 16:9 image (860x484) vertically centered in 860x540 matte (#050506)
    viewport = frame(
        "CleanCameraViewport",
        220,
        40,
        860,
        540,
        fill=BG_MATTE,
        children=[
            # Image target rectangle (filled via Step 2 image.place)
            rect("CamFeed_Screen02_Fire", 0, 28, 860, 484, fill="#0D0D0F"),
            # ONLY crisp 0px bounding boxes + flush 0px tags
            # Smoke plume box
            rect("BBox_Smoke", 464, 57, 215, 189, fill=None, stroke=SEM_SMOKE, stroke_w=2),
            frame("Tag_Smoke", 464, 37, 92, 20, fill=SEM_SMOKE, children=[
                text("SMOKE 87%", 6, 3, size=12, color="#FFFFFF", weight=700, mono=True),
            ]),
            # Fire flames box
            rect("BBox_Fire", 490, 197, 164, 175, fill=None, stroke=SEM_FIRE, stroke_w=2),
            frame("Tag_Fire", 490, 177, 78, 20, fill=SEM_FIRE, children=[
                text("FIRE 94%", 6, 3, size=12, color="#FFFFFF", weight=700, mono=True),
            ]),
        ],
    )

    # 2. External Fire Detection Status & Source Bar (x=220, y=580, w=860, h=48)
    sources = [("WEBCAM 0", True, 96), ("VIDEO", False, 76), ("IMAGE", False, 76), ("RTSP", False, 72)]
    src_nodes: list[dict] = []
    sx = 0
    for slbl, sact, sw in sources:
        src_nodes.append(
            frame(
                f"Src_{slbl}",
                sx,
                0,
                sw,
                28,
                fill=ACCENT_NVIDIA_DIM if sact else BG_CANVAS,
                stroke=ACCENT_NVIDIA if sact else BORDER_STRONG,
                stroke_w=1,
                children=[
                    text(slbl, 0, 7, size=10, color=ACCENT_NVIDIA if sact else TEXT_SECONDARY, weight=700 if sact else 500, mono=True, width=sw, align="center"),
                ],
            )
        )
        sx += sw

    status_bar = frame(
        "DetectionStatusBar",
        220,
        580,
        860,
        48,
        fill=BG_PANEL,
        stroke=BORDER_HAIRLINE,
        stroke_sides=(1, 0, 1, 0),
        children=[
            # Clean external fire status block
            frame(
                "FireStatusBlock",
                0,
                0,
                390,
                48,
                fill=SEM_FIRE_DIM,
                stroke=BORDER_HAIRLINE,
                stroke_sides=(0, 1, 0, 0),
                children=[
                    rect("FireStatusRail", 0, 0, 3, 48, fill=SEM_FIRE),
                    icon("flame-hazard", 14, 16, size=16, color=SEM_FIRE, stroke_w=1.8),
                    text("FIRE DETECTED", 38, 15, size=13, color=SEM_FIRE, weight=700, mono=True),
                    text("1 FIRE · 1 SMOKE · MAX 94%", 168, 16, size=12, color=TEXT_PRIMARY, weight=500, mono=True),
                ],
            ),
            # Source selector
            text("SOURCE", 464, 17, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            frame("SourceSwitcher", 524, 10, 320, 28, fill=BG_CANVAS, children=src_nodes),
        ],
    )

    # 3. External Real-Time FPS Line Chart Pane (x=220, y=628, w=860, h=272)
    # Realistic 60s trace spanning all 3 zones: cold-start <5 (Red) -> ramp 5-30 (Yellow) -> steady 44-52 (Green)
    fps_trace_main = [
        (0.00, 3.2), (0.04, 4.1), (0.08, 3.8), (0.12, 4.9),
        (0.16, 11.4), (0.21, 18.2), (0.26, 24.5), (0.31, 28.8),
        (0.36, 36.4), (0.42, 44.0), (0.48, 47.6), (0.54, 49.2),
        (0.60, 46.8), (0.66, 51.4), (0.72, 52.4), (0.78, 48.9),
        (0.84, 47.2), (0.90, 49.5), (0.95, 48.8), (1.00, 48.2),
    ]
    fps_vals = [p[1] for p in fps_trace_main]
    min_fps = min(fps_vals)
    avg_fps = sum(fps_vals) / len(fps_vals)
    max_fps = max(fps_vals)
    zone_col_map = {"crit": FPS_CRIT, "warn": FPS_WARN, "ok": FPS_OK}
    fps_chart_children: list[dict] = [
        # Header row (computed directly from trace; color matches threshold legend)
        text("REAL-TIME INFERENCE THROUGHPUT (60S WINDOW)", 16, 12, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
        text(f"MIN {min_fps:.1f}", 420, 12, size=12, color=zone_col_map[_fps_zone(min_fps)], weight=600, mono=True),
        text(f"AVG {avg_fps:.1f}", 494, 12, size=12, color=zone_col_map[_fps_zone(avg_fps)], weight=600, mono=True),
        text(f"MAX {max_fps:.1f}", 574, 12, size=12, color=zone_col_map[_fps_zone(max_fps)], weight=600, mono=True),
        text("LAT 18.4ms", 654, 12, size=12, color=TEXT_SECONDARY, weight=500, mono=True),
        # Live large mono FPS value
        text("48.2", 748, 6, size=28, color=FPS_OK, weight=600, mono=True, width=72, align="right"),
        text("FPS", 824, 18, size=10, color=TEXT_MUTED, weight=600, mono=True),
    ]
    fps_chart_children.extend(build_fps_plot_nodes(52, 44, 792, 180, fps_trace_main, show_x_ticks=True, compact=False))

    # Threshold Legend Footer (y=246)
    fps_chart_children.extend([
        rect("LegCrit", 52, 249, 8, 8, fill=FPS_CRIT),
        text("<5 FPS CRITICAL", 66, 246, size=10, color=TEXT_SECONDARY, weight=600, mono=True),
        rect("LegWarn", 204, 249, 8, 8, fill=FPS_WARN),
        text("5–30 FPS CAUTION", 218, 246, size=10, color=TEXT_SECONDARY, weight=600, mono=True),
        rect("LegOk", 364, 249, 8, 8, fill=FPS_OK),
        text(">=30 FPS NOMINAL", 378, 246, size=10, color=TEXT_SECONDARY, weight=600, mono=True),
        text("EXTERNAL TELEMETRY · ZERO VIEWPORT OVERLAY", 564, 246, size=10, color=TEXT_MUTED, weight=500, mono=True, width=280, align="right"),
    ])

    fps_panel = frame(
        "ExternalFpsChartPane",
        220,
        628,
        860,
        272,
        fill=BG_CHROME,
        children=fps_chart_children,
    )

    # 4. Right Telemetry & Controls Rail (x=1080, y=40, w=360, h=860)
    # 2x2 Hairline KPI Grid (h=152)
    kpi_grid = frame(
        "KpiGrid2x2",
        0,
        0,
        360,
        152,
        fill=BG_PANEL,
        stroke=BORDER_HAIRLINE,
        stroke_sides=(0, 0, 1, 0),
        children=[
            vline("KpiVDiv", 180, 0, 152),
            hline("KpiHDiv", 0, 76, 360),
            # Cell (0,0) FIRE
            rect("KpiFireBar", 0, 0, 2, 76, fill=SEM_FIRE),
            text("FIRE DETECTIONS", 16, 10, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            text("1", 16, 26, size=28, color=SEM_FIRE, weight=600, mono=True),
            text("CONF 94%", 94, 42, size=10, color=TEXT_SECONDARY, mono=True),
            # Cell (1,0) SMOKE
            rect("KpiSmokeBar", 181, 0, 2, 76, fill=SEM_SMOKE),
            text("SMOKE DETECTIONS", 196, 10, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            text("1", 196, 26, size=28, color=SEM_SMOKE, weight=600, mono=True),
            text("CONF 87%", 274, 42, size=10, color=TEXT_SECONDARY, mono=True),
            # Cell (0,1) LATENCY
            text("INFERENCE LATENCY", 16, 86, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            text("18.4 ms", 16, 106, size=20, color=TEXT_PRIMARY, weight=600, mono=True),
            text("640×640 Tensor", 16, 132, size=10, color=TEXT_MUTED, mono=True),
            # Cell (1,1) BACKEND
            text("ACTIVE BACKEND", 196, 86, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            text("DirectML", 196, 106, size=20, color=ACCENT_NVIDIA, weight=600, mono=True),
            text("AC Performance", 196, 132, size=10, color=SEM_CLEAR, mono=True),
        ],
    )

    # Inference Parameters (y=152..456, h=304)
    def build_sharp_slider(sy: float, label: str, val_str: str, frac: float) -> list[dict]:
        tw = 328
        fw = int(tw * frac)
        return [
            text(label, 16, sy, size=12, color=TEXT_SECONDARY, weight=500),
            text(val_str, 264, sy, size=12, color=ACCENT_NVIDIA, weight=600, mono=True, width=80, align="right"),
            rect(f"Track_{label}", 16, sy + 24, tw, 2, fill=BORDER_STRONG),
            rect(f"Fill_{label}", 16, sy + 24, fw, 2, fill=ACCENT_NVIDIA),
            rect(f"Thumb_{label}", 16 + fw - 3, sy + 18, 6, 14, fill=TEXT_PRIMARY, stroke=ACCENT_NVIDIA, stroke_w=1),
        ]

    # Tensor size 3-segment bar
    tensor_segs = [("320×320", False), ("480×480", False), ("640×640", True)]
    ts_nodes: list[dict] = []
    for idx, (tlbl, tact) in enumerate(tensor_segs):
        ts_nodes.append(
            frame(
                f"Tensor_{tlbl}",
                idx * 109,
                0,
                110 if idx == 2 else 109,
                28,
                fill=ACCENT_NVIDIA_DIM if tact else BG_CANVAS,
                stroke=ACCENT_NVIDIA if tact else BORDER_STRONG,
                stroke_w=1,
                children=[
                    text(tlbl, 0, 7, size=12, color=ACCENT_NVIDIA if tact else TEXT_SECONDARY, weight=700 if tact else 500, mono=True, width=109, align="center"),
                ],
            )
        )

    # Class filter 2x2 toggles (consistent counts: Fire 1, Smoke 1, Light 0, Non-Fire 0)
    classes = [
        ("FIRE", "1", SEM_FIRE, True, 16, 212),
        ("SMOKE", "1", SEM_SMOKE, True, 184, 212),
        ("LIGHT", "0", SEM_LIGHT, False, 16, 250),
        ("NON-FIRE", "0", SEM_NONFIRE, False, 184, 250),
    ]
    cls_nodes: list[dict] = []
    for clbl, ccnt, ccol, cen, cx, cy in classes:
        cls_nodes.append(
            frame(
                f"Cls_{clbl}",
                cx,
                cy,
                160,
                30,
                fill=BG_SURFACE if cen else BG_CANVAS,
                stroke=ccol if cen else BORDER_HAIRLINE,
                stroke_w=1,
                children=[
                    rect(f"Sq_{clbl}", 10, 10, 10, 10, fill=ccol if cen else BG_CANVAS, stroke=ccol if cen else BORDER_STRONG, stroke_w=1),
                    text(clbl, 28, 8, size=12, color=TEXT_PRIMARY if cen else TEXT_MUTED, weight=600 if cen else 400, mono=True),
                    text(ccnt, 122, 8, size=12, color=ccol if cen else TEXT_MUTED, weight=700, mono=True, width=28, align="right"),
                ],
            )
        )

    params_pane = frame(
        "InferenceParamsPane",
        0,
        152,
        360,
        296,
        fill=BG_PANEL,
        stroke=BORDER_HAIRLINE,
        stroke_sides=(0, 0, 1, 0),
        children=[
            text("INFERENCE PARAMETERS", 16, 14, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            *build_sharp_slider(36, "Confidence Threshold", "0.35", 0.35),
            *build_sharp_slider(84, "NMS IoU Threshold", "0.45", 0.45),
            text("INPUT TENSOR SIZE", 16, 134, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            frame("TensorBar", 16, 152, 328, 28, fill=BG_CANVAS, children=ts_nodes),
            text("CLASS FILTERS (LIVE COUNT)", 16, 192, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            *cls_nodes,
        ],
    )

    # Recent Event Stream (y=448..860, h=412)
    events = [
        ("20:54:12", "FIRE", "94.2%", "CAM-01", SEM_FIRE, SEM_FIRE_DIM),
        ("20:54:11", "SMOKE", "87.5%", "CAM-01", SEM_SMOKE, SEM_SMOKE_DIM),
        ("20:54:09", "FIRE", "92.8%", "CAM-01", SEM_FIRE, SEM_FIRE_DIM),
        ("20:54:07", "SMOKE", "85.1%", "CAM-01", SEM_SMOKE, SEM_SMOKE_DIM),
        ("20:54:04", "FIRE", "91.0%", "CAM-01", SEM_FIRE, SEM_FIRE_DIM),
        ("20:54:01", "SMOKE", "83.4%", "CAM-01", SEM_SMOKE, SEM_SMOKE_DIM),
        ("20:53:58", "FIRE", "88.7%", "CAM-01", SEM_FIRE, SEM_FIRE_DIM),
        ("20:53:55", "SMOKE", "81.9%", "CAM-01", SEM_SMOKE, SEM_SMOKE_DIM),
    ]
    log_children: list[dict] = [
        text("RECENT DETECTION EVENTS", 16, 14, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
        frame(
            "BtnExportCsv",
            258,
            10,
            86,
            22,
            fill=BG_ELEVATED,
            stroke=BORDER_STRONG,
            stroke_w=1,
            children=[
                text("EXPORT CSV", 0, 4, size=10, color=TEXT_PRIMARY, weight=600, mono=True, width=86, align="center"),
            ],
        ),
        # Table header
        frame(
            "LogTblHeader",
            0,
            40,
            360,
            26,
            fill=BG_SURFACE,
            stroke=BORDER_HAIRLINE,
            stroke_sides=(1, 0, 1, 0),
            children=[
                text("TIME", 16, 6, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
                text("CLASS", 98, 6, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
                text("CONF", 184, 6, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
                text("SOURCE", 272, 6, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            ],
        ),
    ]
    for idx, (ts, cls_s, conf_s, cam_s, col, dim) in enumerate(events):
        ry = 66 + idx * 40
        log_children.append(
            frame(
                f"EvtRow_{idx}",
                0,
                ry,
                360,
                40,
                fill=BG_PANEL if idx % 2 == 0 else BG_CHROME,
                stroke=BORDER_HAIRLINE,
                stroke_sides=(0, 0, 1, 0),
                children=[
                    text(ts, 16, 12, size=12, color=TEXT_MUTED, mono=True),
                    frame(f"Tag_{idx}", 98, 10, 62, 20, fill=dim, stroke=col, stroke_w=1, children=[
                        text(cls_s, 0, 3, size=10, color=col, weight=700, mono=True, width=62, align="center"),
                    ]),
                    text(conf_s, 184, 12, size=12, color=TEXT_PRIMARY, weight=600, mono=True),
                    text(cam_s, 272, 12, size=12, color=TEXT_SECONDARY, mono=True),
                ],
            )
        )

    events_pane = frame("RecentEventsPane", 0, 448, 360, 412, fill=BG_PANEL, children=log_children)

    right_rail = frame(
        "RightTelemetryRail",
        1080,
        40,
        360,
        860,
        fill=BG_PANEL,
        stroke=BORDER_HAIRLINE,
        stroke_sides=(0, 0, 0, 1),
        children=[kpi_grid, params_pane, events_pane],
    )

    return frame(
        "02_Live_Monitor_NVIDIA",
        fx,
        fy,
        1440,
        900,
        fill=BG_CANVAS,
        children=[build_sidebar("live"), top_strip, viewport, status_bar, fps_panel, right_rail],
    )


# ==============================================================================
# SCREEN 03: 03_Camera_Resolution_Matrix (1440x900)
# ==============================================================================
def build_screen_03(fx: float, fy: float) -> dict:
    top_right = [
        frame(
            "BtnReprobe",
            1048,
            7,
            156,
            26,
            fill=BG_ELEVATED,
            stroke=BORDER_STRONG,
            stroke_w=1,
            children=[
                icon("probe-refresh", 10, 5, size=16, color=TEXT_PRIMARY, stroke_w=1.6),
                text("RE-PROBE HARDWARE", 32, 6, size=10, color=TEXT_PRIMARY, weight=600, mono=True),
            ],
        ),
    ]
    top_strip = build_top_strip("CAMERAS  //  RESOLUTION CAPABILITY MATRIX (4K UHD -> 320×240)", top_right)

    # Top Device Probe Strip (x=220, y=40, w=1220, h=60)
    probe_bar = frame(
        "DeviceProbeBar",
        220,
        40,
        1220,
        60,
        fill=BG_PANEL,
        stroke=BORDER_HAIRLINE,
        stroke_sides=(0, 0, 1, 0),
        children=[
            text("CAPTURE DEVICE", 16, 22, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            frame(
                "CameraDropdown",
                132,
                14,
                386,
                32,
                fill=BG_SURFACE,
                stroke=BORDER_STRONG,
                stroke_w=1,
                children=[
                    icon("camera-matrix", 10, 8, size=16, color=ACCENT_NVIDIA, stroke_w=1.6),
                    text("CAM-01 · Logitech C920 HD Pro (DirectShow)", 34, 8, size=12, color=TEXT_PRIMARY, weight=600, mono=True),
                    text("v", 364, 8, size=12, color=TEXT_MUTED, weight=700, mono=True),
                ],
            ),
            frame(
                "ProbeStatusBadge",
                536,
                14,
                668,
                32,
                fill=BG_CANVAS,
                stroke=BORDER_HAIRLINE,
                stroke_w=1,
                children=[
                    rect("ProbeOkSq", 14, 12, 8, 8, fill=SEM_CLEAR),
                    text("DEVICE PROBED: 10 MODES", 30, 9, size=12, color=TEXT_PRIMARY, weight=600, mono=True),
                    vline("ProbeSep1", 254, 0, 32),
                    text("8 SUPPORTED", 254, 9, size=12, color=SEM_CLEAR, weight=700, mono=True, width=136, align="center"),
                    vline("ProbeSep2", 390, 0, 32),
                    text("2 UNSUPPORTED (HARDWARE LIMIT)", 390, 9, size=12, color=TEXT_MUTED, weight=600, mono=True, width=278, align="center"),
                ],
            ),
        ],
    )

    # Left Resolution Capability Matrix (x=220, y=100, w=830, h=800)
    rows_data = [
        ("3840 × 2160", "4K UHD", "16:9", "—", "—", "—", "unsupported"),
        ("2560 × 1440", "QHD", "16:9", "—", "—", "—", "unsupported"),
        ("1920 × 1080", "FHD", "16:9", "MJPG", "30 FPS", "36.4 FPS", "supported"),
        ("1600 × 900", "HD+", "16:9", "MJPG", "30 FPS", "41.0 FPS", "supported"),
        ("1280 × 720", "HD", "16:9", "MJPG", "60 FPS", "48.2 FPS", "active"),
        ("960 × 540", "qHD", "16:9", "MJPG", "60 FPS", "51.0 FPS", "supported"),
        ("800 × 600", "SVGA", "4:3", "YUY2", "30 FPS", "52.4 FPS", "supported"),
        ("640 × 480", "VGA", "4:3", "YUY2", "60 FPS", "54.8 FPS", "supported"),
        ("480 × 360", "nHD", "4:3", "YUY2", "60 FPS", "56.0 FPS", "supported"),
        ("320 × 240", "QVGA", "4:3", "YUY2", "60 FPS", "58.2 FPS", "supported"),
    ]

    matrix_children: list[dict] = [
        # Table Header (h=36)
        frame(
            "ResMatrixHeader",
            0,
            0,
            830,
            36,
            fill=BG_SURFACE,
            stroke=BORDER_HAIRLINE,
            stroke_sides=(0, 0, 1, 0),
            children=[
                text("STATE", 16, 11, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
                text("RESOLUTION", 72, 11, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
                text("TIER", 200, 11, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
                text("ASPECT", 282, 11, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
                text("PIXEL FMT", 358, 11, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
                text("MAX CAM", 456, 11, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
                text("EST. YOLO", 548, 11, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
                text("MODE SELECTION", 650, 11, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            ],
        )
    ]

    for idx, (res_str, tier, aspect, fmt, max_cam, est_fps, state) in enumerate(rows_data):
        ry = 36 + idx * 62
        is_unsup = state == "unsupported"
        is_act = state == "active"

        rfill = BG_DISABLED if is_unsup else BG_SURFACE if is_act else (BG_PANEL if idx % 2 == 0 else BG_CHROME)
        rc: list[dict] = []
        if is_act:
            rc.append(rect("ActiveResRail", 0, 0, 3, 62, fill=ACCENT_NVIDIA))

        # State Icon
        if is_unsup:
            rc.append(icon("lock-unsupported", 20, 23, size=16, color=TEXT_DISABLED, stroke_w=1.6))
        elif is_act:
            rc.append(rect("StateActSq", 22, 25, 12, 12, fill=ACCENT_NVIDIA))
        else:
            rc.append(icon("check-sharp", 20, 23, size=16, color=SEM_CLEAR, stroke_w=1.8))

        tcol = TEXT_DISABLED if is_unsup else TEXT_PRIMARY if is_act else TEXT_PRIMARY
        scol = TEXT_DISABLED if is_unsup else TEXT_PRIMARY if is_act else TEXT_SECONDARY
        fcol = TEXT_DISABLED if is_unsup else ACCENT_NVIDIA if is_act else SEM_CLEAR

        rc.append(text(res_str, 72, 23, size=13, color=tcol, weight=700 if is_act else 500, mono=True))
        rc.append(text(tier, 200, 24, size=12, color=scol, weight=600 if is_act else 500, mono=True))
        rc.append(text(aspect, 282, 24, size=12, color=scol, mono=True))
        rc.append(text(fmt, 358, 24, size=12, color=scol, mono=True))
        rc.append(text(max_cam, 456, 24, size=12, color=scol, mono=True))
        rc.append(text(est_fps, 548, 24, size=12, color=fcol, weight=600, mono=True))

        # Action / Disabled indicator
        if is_unsup:
            rc.append(
                frame(
                    f"UnsupBadge_{idx}",
                    650,
                    18,
                    164,
                    26,
                    fill=BG_CANVAS,
                    stroke=BORDER_HAIRLINE,
                    stroke_w=1,
                    children=[
                        text("UNSUPPORTED BY DEVICE", 0, 6, size=10, color=TEXT_DISABLED, weight=600, mono=True, width=164, align="center"),
                    ],
                )
            )
        elif is_act:
            rc.append(
                frame(
                    f"ActBadge_{idx}",
                    650,
                    18,
                    164,
                    26,
                    fill=ACCENT_NVIDIA,
                    children=[
                        text("ACTIVE MODE", 0, 6, size=10, color=BG_CANVAS, weight=700, mono=True, width=164, align="center"),
                    ],
                )
            )
        else:
            rc.append(
                frame(
                    f"SelBtn_{idx}",
                    650,
                    18,
                    164,
                    26,
                    fill=BG_ELEVATED,
                    stroke=BORDER_STRONG,
                    stroke_w=1,
                    children=[
                        text("SELECT MODE", 0, 6, size=10, color=TEXT_PRIMARY, weight=600, mono=True, width=164, align="center"),
                    ],
                )
            )

        matrix_children.append(
            frame(
                f"ResRow_{idx}",
                0,
                ry,
                830,
                62,
                fill=rfill,
                stroke=BORDER_HAIRLINE,
                stroke_sides=(0, 0, 1, 0),
                children=rc,
            )
        )

    # Bottom Probe Explanation Strip (y=656..800, h=144)
    matrix_children.append(
        frame(
            "ProbePolicyFooter",
            0,
            656,
            830,
            144,
            fill=BG_CHROME,
            children=[
                text("HARDWARE CAPABILITY NEGOTIATION POLICY", 16, 18, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
                text(
                    "FireGuard AI enumerates native DirectShow / MediaFoundation capture pins across all 10 standard resolutions (4K UHD 3840×2160 down to QVGA 320×240). Modes rejected by the connected webcam sensor are automatically locked and disabled to prevent stream stalls. Connect a 4K-capable camera and click RE-PROBE HARDWARE to unlock higher tiers.",
                    16,
                    38,
                    size=12,
                    color=TEXT_SECONDARY,
                    width=798,
                    line_height=18,
                ),
                rect("LegLockSq", 16, 108, 10, 10, fill=BG_DISABLED, stroke=TEXT_DISABLED, stroke_w=1),
                text("DISABLED: SENSOR HARDWARE LIMIT", 32, 106, size=10, color=TEXT_MUTED, mono=True),
                rect("LegOkSq", 268, 108, 10, 10, fill=SEM_CLEAR),
                text("SUPPORTED: SELECTABLE LIVE", 284, 106, size=10, color=TEXT_SECONDARY, mono=True),
                rect("LegActSq", 494, 108, 10, 10, fill=ACCENT_NVIDIA),
                text("ACTIVE: CURRENTLY STREAMING", 510, 106, size=10, color=ACCENT_NVIDIA, mono=True),
            ],
        )
    )

    matrix_pane = frame("ResolutionMatrixPane", 220, 100, 830, 800, fill=BG_CHROME, children=matrix_children)

    # Right Column: Clean NO FIRE Preview + 3-Zone FPS Transition Chart + Diagnostics (x=1050, y=100, w=390, h=800)
    fps_trace_bench = [
        (0.00, 3.4), (0.08, 2.9), (0.16, 4.4), (0.22, 4.8),
        (0.30, 12.6), (0.40, 18.4), (0.50, 23.8), (0.58, 28.4),
        (0.66, 36.2), (0.76, 44.5), (0.88, 47.9), (1.00, 48.2),
    ]
    diag_rows = [
        ("CAPTURE API", "DirectShow (Hardware Pin)"),
        ("ACTIVE MODE", "1280 × 720 @ 60.0 Hz"),
        ("PIXEL FORMAT", "MJPG (Compressed)"),
        ("USB BANDWIDTH", "14.8 MB/s (USB 2.0 OK)"),
        ("YOLO LETTERBOX", "640 × 640 (0.50x Scale)"),
    ]
    diag_nodes: list[dict] = [
        text("NEGOTIATED STREAM DIAGNOSTICS", 16, 14, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
    ]
    for i, (dk, dv) in enumerate(diag_rows):
        dy = 34 + i * 28
        diag_nodes.append(text(dk, 16, dy, size=10, color=TEXT_MUTED, weight=600, mono=True))
        diag_nodes.append(text(dv, 140, dy, size=12, color=TEXT_PRIMARY, weight=500, mono=True, width=234, align="right"))
        diag_nodes.append(hline(f"DiagDiv_{i}", 16, dy + 22, 358))

    right_col = frame(
        "CameraDiagnosticsRail",
        1050,
        100,
        390,
        800,
        fill=BG_PANEL,
        stroke=BORDER_HAIRLINE,
        stroke_sides=(0, 0, 0, 1),
        children=[
            # Clean NO FIRE preview header + clean image + external NO FIRE bar
            text("CLEAN CAMERA PREVIEW (ZERO HUD)", 16, 14, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            frame(
                "CleanNoFireViewport",
                16,
                34,
                358,
                201,
                fill=BG_MATTE,
                stroke=BORDER_HAIRLINE,
                stroke_w=1,
                children=[
                    rect("CamFeed_Screen03_NoFire", 0, 0, 358, 201, fill="#111113"),
                ],
            ),
            frame(
                "NoFireStatusBar",
                16,
                235,
                358,
                34,
                fill=SEM_CLEAR_DIM,
                stroke=SEM_CLEAR,
                stroke_w=1,
                children=[
                    rect("NoFireRail", 0, 0, 3, 34, fill=SEM_CLEAR),
                    icon("check-sharp", 12, 9, size=16, color=SEM_CLEAR, stroke_w=2.0),
                    text("NO FIRE — SCENE CLEAR", 34, 9, size=12, color=SEM_CLEAR, weight=700, mono=True),
                    text("0 ALERTS", 282, 10, size=10, color=TEXT_PRIMARY, weight=600, mono=True, width=64, align="right"),
                ],
            ),
            # 3-Zone FPS Transition Chart (y=282..546, h=264)
            frame(
                "BenchmarkFpsPane",
                0,
                282,
                390,
                264,
                fill=BG_CHROME,
                stroke=BORDER_HAIRLINE,
                stroke_sides=(1, 0, 1, 0),
                children=[
                    text("FPS TRANSITION BENCHMARK", 16, 12, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
                    text("48.2 FPS", 286, 10, size=14, color=FPS_OK, weight=700, mono=True, width=88, align="right"),
                    *build_fps_plot_nodes(46, 36, 328, 174, fps_trace_bench, show_x_ticks=False, compact=True),
                    text("PROBE STALL -> 1080P -> 720P ACTIVE", 46, 218, size=10, color=TEXT_MUTED, mono=True),
                    rect("B_LegR", 46, 240, 8, 8, fill=FPS_CRIT),
                    text("<5 RED", 58, 237, size=10, color=TEXT_SECONDARY, mono=True),
                    rect("B_LegY", 136, 240, 8, 8, fill=FPS_WARN),
                    text("5-30 YEL", 148, 237, size=10, color=TEXT_SECONDARY, mono=True),
                    rect("B_LegG", 242, 240, 8, 8, fill=FPS_OK),
                    text(">=30 GRN", 254, 237, size=10, color=TEXT_SECONDARY, mono=True),
                ],
            ),
            # Diagnostics table (y=546..726, h=180)
            frame("DiagnosticsPane", 0, 546, 390, 180, fill=BG_PANEL, children=diag_nodes),
            # Apply CTA footer (y=726..800)
            frame(
                "ApplyModeFooter",
                0,
                726,
                390,
                74,
                fill=BG_CHROME,
                stroke=BORDER_HAIRLINE,
                stroke_sides=(1, 0, 0, 0),
                children=[
                    frame(
                        "BtnApplyRes",
                        16,
                        20,
                        358,
                        34,
                        fill=ACCENT_NVIDIA,
                        children=[
                            text("APPLY 1280×720 TO LIVE MONITOR", 0, 9, size=12, color=BG_CANVAS, weight=700, mono=True, width=358, align="center"),
                        ],
                    )
                ],
            ),
        ],
    )

    return frame(
        "03_Camera_Resolution_Matrix",
        fx,
        fy,
        1440,
        900,
        fill=BG_CANVAS,
        children=[build_sidebar("cameras"), top_strip, probe_bar, matrix_pane, right_col],
    )


# ==============================================================================
# SCREEN 04: 04_Settings_Hardware_Active (1440x900)
# ==============================================================================
def build_screen_04(fx: float, fy: float) -> dict:
    top_right = [
        frame(
            "TopRerunBtn",
            856,
            7,
            184,
            26,
            fill=BG_ELEVATED,
            stroke=BORDER_STRONG,
            stroke_w=1,
            children=[
                icon("probe-refresh", 10, 5, size=16, color=TEXT_PRIMARY, stroke_w=1.6),
                text("RE-RUN SETUP WIZARD", 32, 6, size=10, color=TEXT_PRIMARY, weight=600, mono=True),
            ],
        ),
        frame(
            "TopApplyBtn",
            1050,
            7,
            154,
            26,
            fill=ACCENT_NVIDIA,
            children=[
                text("APPLY & RELOAD", 0, 6, size=10, color=BG_CANVAS, weight=700, mono=True, width=154, align="center"),
            ],
        ),
    ]
    top_strip = build_top_strip("SETTINGS  //  ACTIVE HARDWARE, ENGINE & SYSTEM CONFIGURATION", top_right)

    # LEFT COLUMN (x=220, y=40, w=610, h=860): Compute, GPU, Backend, Discharge
    # 1. Active Hardware & Dedicated GPU Toggle (h=204)
    sec_hw = frame(
        "Set_Hardware",
        0,
        0,
        610,
        204,
        fill=BG_PANEL,
        stroke=BORDER_HAIRLINE,
        stroke_sides=(0, 0, 1, 0),
        children=[
            text("ACTIVE HARDWARE & DEDICATED GPU", 20, 16, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            frame(
                "HwReadoutBox",
                20,
                38,
                570,
                84,
                fill=BG_CANVAS,
                stroke=BORDER_HAIRLINE,
                stroke_w=1,
                children=[
                    vline("HwMidV", 285, 0, 84),
                    hline("HwMidH", 0, 42, 570),
                    text("CPU", 12, 6, size=10, color=TEXT_MUTED, mono=True),
                    text("AMD Ryzen 3 3300X (4C/8T)", 12, 20, size=12, color=TEXT_PRIMARY, weight=600, mono=True),
                    text("GPU", 297, 6, size=10, color=TEXT_MUTED, mono=True),
                    text("NVIDIA RTX 2060 SUPER", 297, 20, size=12, color=ACCENT_NVIDIA, weight=600, mono=True),
                    text("VRAM / DRIVER", 12, 48, size=10, color=TEXT_MUTED, mono=True),
                    text("8192 MB GDDR6 · 566.36", 12, 62, size=12, color=TEXT_SECONDARY, mono=True),
                    text("ACCELERATORS", 297, 48, size=10, color=TEXT_MUTED, mono=True),
                    text("DirectML · CUDA · OpenVINO", 297, 62, size=12, color=SEM_CLEAR, mono=True),
                ],
            ),
            text("DEDICATED GPU MODE", 20, 134, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            frame(
                "Toggle_dGPU_Yes",
                20,
                154,
                285,
                34,
                fill=ACCENT_NVIDIA_DIM,
                stroke=ACCENT_NVIDIA,
                stroke_w=1,
                children=[
                    rect("DgpuRail", 0, 0, 3, 34, fill=ACCENT_NVIDIA),
                    icon("gpu-dedicated", 12, 9, size=16, color=ACCENT_NVIDIA, stroke_w=1.6),
                    text("YES — USE DEDICATED GPU", 36, 9, size=12, color=ACCENT_NVIDIA, weight=700, mono=True),
                ],
            ),
            frame(
                "Toggle_dGPU_No",
                305,
                154,
                285,
                34,
                fill=BG_CANVAS,
                stroke=BORDER_STRONG,
                stroke_w=1,
                children=[
                    icon("hw-chip", 12, 9, size=16, color=TEXT_MUTED, stroke_w=1.6),
                    text("NO — INTEGRATED / CPU ONLY", 36, 9, size=12, color=TEXT_SECONDARY, weight=500, mono=True),
                ],
            ),
        ],
    )

    # 2. Inference Execution Backend (y=204..544, h=340)
    backends = [
        ("ONNX Runtime — DirectML", "ACTIVE", ACCENT_NVIDIA, ACCENT_NVIDIA_DIM, "Universal DX12 GPU · best.onnx · 18.4 ms", True),
        ("NVIDIA TensorRT / CUDA", "READY", TEXT_SECONDARY, BG_CANVAS, "FP16 Engine Cache · Ultra-Low Latency", False),
        ("OpenVINO IR Runtime", "READY", TEXT_SECONDARY, BG_CANVAS, "Intel CPU / iGPU · best.xml (IR v11)", False),
        ("ONNX Runtime — CPU", "FALLBACK", TEXT_MUTED, BG_CANVAS, "Multi-Thread x64 · 100% Portable", False),
    ]
    bk_nodes: list[dict] = [
        text("INFERENCE EXECUTION BACKEND", 20, 16, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
    ]
    for idx, (bname, bstat, bcol, bdim, bsub, bact) in enumerate(backends):
        by = 42 + idx * 70
        bc: list[dict] = []
        if bact:
            bc.append(rect("BkRail", 0, 0, 3, 62, fill=ACCENT_NVIDIA))
        bc.append(text(bname, 16, 10, size=13, color=TEXT_PRIMARY if bact else TEXT_SECONDARY, weight=600))
        bc.append(text(bsub, 16, 34, size=12, color=TEXT_SECONDARY if bact else TEXT_MUTED, mono=True))
        bc.append(
            frame(
                f"BkTag_{idx}",
                466,
                19,
                88,
                24,
                fill=bdim,
                stroke=bcol if bact else BORDER_STRONG,
                stroke_w=1,
                children=[
                    text(bstat, 0, 5, size=10, color=bcol, weight=700, mono=True, width=88, align="center"),
                ],
            )
        )
        bk_nodes.append(
            frame(
                f"BackendRow_{idx}",
                20,
                by,
                570,
                62,
                fill=BG_SURFACE if bact else BG_CHROME,
                stroke=ACCENT_NVIDIA if bact else BORDER_HAIRLINE,
                stroke_w=1,
                children=bc,
            )
        )

    sec_bk = frame("Set_Backends", 0, 204, 610, 340, fill=BG_PANEL, stroke=BORDER_HAIRLINE, stroke_sides=(0, 0, 1, 0), children=bk_nodes)

    # 3. Power & Discharge Profile (y=544..860, h=316)
    p_opts = [
        ("AC PERFORMANCE", "UNLIMITED FPS", True),
        ("BALANCED", "30 FPS CAP", False),
        ("BATTERY ECO", "15 FPS CAP", False),
    ]
    p_cards: list[dict] = []
    for idx, (pl, ps, pa) in enumerate(p_opts):
        p_cards.append(
            frame(
                f"SetPwr_{idx}",
                20 + idx * 192,
                40,
                184,
                68,
                fill=BG_SURFACE if pa else BG_CHROME,
                stroke=ACCENT_NVIDIA if pa else BORDER_HAIRLINE,
                stroke_w=1,
                children=[
                    *([] if not pa else [rect("PwrTop", 0, 0, 184, 2, fill=ACCENT_NVIDIA)]),
                    icon("power-discharge", 12, 14, size=16, color=ACCENT_NVIDIA if pa else TEXT_MUTED, stroke_w=1.6),
                    text(pl, 34, 14, size=10, color=TEXT_PRIMARY if pa else TEXT_SECONDARY, weight=700, mono=True),
                    text(ps, 12, 42, size=12, color=ACCENT_NVIDIA if pa else TEXT_MUTED, weight=600, mono=True),
                ],
            )
        )

    fps_caps = [("UNLIMITED", True), ("60 FPS", False), ("30 FPS", False), ("15 FPS", False)]
    cap_nodes: list[dict] = []
    for idx, (cl, ca) in enumerate(fps_caps):
        cap_nodes.append(
            frame(
                f"Cap_{idx}",
                idx * 142,
                0,
                144 if idx == 3 else 142,
                30,
                fill=ACCENT_NVIDIA_DIM if ca else BG_CANVAS,
                stroke=ACCENT_NVIDIA if ca else BORDER_STRONG,
                stroke_w=1,
                children=[
                    text(cl, 0, 8, size=10, color=ACCENT_NVIDIA if ca else TEXT_SECONDARY, weight=700 if ca else 500, mono=True, width=142, align="center"),
                ],
            )
        )

    sec_pwr = frame(
        "Set_Power",
        0,
        544,
        610,
        316,
        fill=BG_PANEL,
        children=[
            text("POWER & DISCHARGE PROFILE", 20, 16, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            *p_cards,
            text("TARGET FPS CEILING", 20, 126, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            frame("FpsCapBar", 20, 146, 570, 30, fill=BG_CANVAS, children=cap_nodes),
            # CPU Threads & Auto-probe row
            text("CPU WORKER THREADS", 20, 198, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            frame("ThreadBox", 20, 218, 270, 34, fill=BG_CANVAS, stroke=BORDER_STRONG, stroke_w=1, children=[
                text("8 THREADS (AUTO)", 12, 9, size=12, color=TEXT_PRIMARY, weight=600, mono=True),
                text("-  |  +", 212, 9, size=12, color=TEXT_MUTED, weight=700, mono=True),
            ]),
            text("WEBCAM HARDWARE PROBE", 316, 198, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            frame("ProbeToggleBox", 316, 218, 274, 34, fill=BG_CANVAS, stroke=BORDER_STRONG, stroke_w=1, children=[
                text("Auto-probe on startup", 12, 9, size=12, color=TEXT_SECONDARY),
                frame("ToggleOn1", 214, 5, 52, 24, fill=ACCENT_NVIDIA_DIM, stroke=ACCENT_NVIDIA, stroke_w=1, children=[
                    text("ON", 0, 5, size=10, color=ACCENT_NVIDIA, weight=700, mono=True, width=52, align="center"),
                ]),
            ]),
            text("Thermal guard: lowers FPS cap automatically if laptop switches to DC battery.", 20, 270, size=12, color=TEXT_MUTED),
        ],
    )

    left_col = frame(
        "SettingsLeftCol",
        220,
        40,
        610,
        860,
        fill=BG_PANEL,
        stroke=BORDER_HAIRLINE,
        stroke_sides=(0, 1, 0, 0),
        children=[sec_hw, sec_bk, sec_pwr],
    )

    # RIGHT COLUMN (x=830, y=40, w=610, h=860): Models, Accent Theme, Alerts, Persistence
    # 1. Model File Paths (h=228)
    sec_models = frame(
        "Set_Models",
        0,
        0,
        610,
        228,
        fill=BG_PANEL,
        stroke=BORDER_HAIRLINE,
        stroke_sides=(0, 0, 1, 0),
        children=[
            text("MODEL FILE PATHS", 20, 16, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            text("ONNX Model (YOLO26m · 4 Classes)", 20, 40, size=12, color=TEXT_SECONDARY),
            frame("InputOnnx", 20, 62, 474, 32, fill=BG_CANVAS, stroke=BORDER_STRONG, stroke_w=1, children=[
                text(r"Models\best.onnx", 12, 8, size=12, color=TEXT_PRIMARY, mono=True),
            ]),
            frame("BrowseOnnx", 502, 62, 88, 32, fill=BG_ELEVATED, stroke=BORDER_STRONG, stroke_w=1, children=[
                text("BROWSE", 0, 9, size=10, color=TEXT_PRIMARY, weight=600, mono=True, width=88, align="center"),
            ]),
            text("OpenVINO IR Model (XML + BIN)", 20, 108, size=12, color=TEXT_SECONDARY),
            frame("InputOV", 20, 130, 474, 32, fill=BG_CANVAS, stroke=BORDER_STRONG, stroke_w=1, children=[
                text(r"Models\best_openvino_model\best.xml", 12, 8, size=12, color=TEXT_PRIMARY, mono=True),
            ]),
            frame("BrowseOV", 502, 130, 88, 32, fill=BG_ELEVATED, stroke=BORDER_STRONG, stroke_w=1, children=[
                text("BROWSE", 0, 9, size=10, color=TEXT_PRIMARY, weight=600, mono=True, width=88, align="center"),
            ]),
            text("FP16 ENGINE CACHE", 20, 180, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            text(r"%LocalAppData%\FireGuardAI\trt_cache", 156, 179, size=12, color=TEXT_MUTED, mono=True),
            frame("ToggleFP16", 514, 174, 76, 24, fill=ACCENT_NVIDIA_DIM, stroke=ACCENT_NVIDIA, stroke_w=1, children=[
                text("ENABLED", 0, 5, size=10, color=ACCENT_NVIDIA, weight=700, mono=True, width=76, align="center"),
            ]),
        ],
    )

    # 2. Platform Accent Theme (y=228..428, h=200)
    themes = [
        ("AUTO-DETECT", "Hardware Match", TEXT_SECONDARY, False),
        ("NVIDIA", "#76B900", ACCENT_NVIDIA, True),
        ("AMD", "#ED1C24", ACCENT_AMD, False),
        ("INTEL", "#0071C5", ACCENT_INTEL, False),
    ]
    th_nodes: list[dict] = [
        text("HARDWARE PLATFORM ACCENT THEME", 20, 16, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
    ]
    for idx, (tname, thex, tcol, tact) in enumerate(themes):
        tx = 20 + idx * 145
        th_nodes.append(
            frame(
                f"ThemeTile_{tname}",
                tx,
                42,
                135,
                94,
                fill=BG_SURFACE if tact else BG_CHROME,
                stroke=tcol if tact else BORDER_HAIRLINE,
                stroke_w=1,
                children=[
                    rect(f"Swatch_{tname}", 12, 12, 24, 24, fill=tcol if tname != "AUTO-DETECT" else BG_ELEVATED, stroke=BORDER_STRONG, stroke_w=1),
                    text(tname, 12, 46, size=12, color=TEXT_PRIMARY if tact else TEXT_SECONDARY, weight=700 if tact else 600, mono=True),
                    text(thex, 12, 66, size=10, color=tcol if tact else TEXT_MUTED, mono=True),
                ],
            )
        )
    th_nodes.append(
        text("Accent applies strictly to active rails, primary actions & focus borders — obsidian surfaces stay neutral.", 20, 156, size=12, color=TEXT_MUTED)
    )
    sec_theme = frame("Set_Theme", 0, 228, 610, 200, fill=BG_PANEL, stroke=BORDER_HAIRLINE, stroke_sides=(0, 0, 1, 0), children=th_nodes)

    # 3. Alerts & Capture Storage (y=428..644, h=216)
    sec_alerts = frame(
        "Set_Alerts",
        0,
        428,
        610,
        216,
        fill=BG_PANEL,
        stroke=BORDER_HAIRLINE,
        stroke_sides=(0, 0, 1, 0),
        children=[
            text("ALERTS & CAPTURE STORAGE", 20, 16, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            text("Snapshot Directory", 20, 42, size=12, color=TEXT_SECONDARY),
            frame("SnapDirInput", 20, 64, 474, 32, fill=BG_CANVAS, stroke=BORDER_STRONG, stroke_w=1, children=[
                text(r"Screenshots\AutoAlerts", 12, 8, size=12, color=TEXT_PRIMARY, mono=True),
            ]),
            frame("BrowseSnap", 502, 64, 88, 32, fill=BG_ELEVATED, stroke=BORDER_STRONG, stroke_w=1, children=[
                text("BROWSE", 0, 9, size=10, color=TEXT_PRIMARY, weight=600, mono=True, width=88, align="center"),
            ]),
            # 3 crisp toggle rows
            frame("RowAutoSnap", 20, 114, 275, 34, fill=BG_CANVAS, stroke=BORDER_HAIRLINE, stroke_w=1, children=[
                text("Auto-Snapshot on Fire", 12, 9, size=12, color=TEXT_PRIMARY),
                frame("TglSnap", 215, 5, 50, 24, fill=SEM_CLEAR_DIM, stroke=SEM_CLEAR, stroke_w=1, children=[
                    text("ON", 0, 5, size=10, color=SEM_CLEAR, weight=700, mono=True, width=50, align="center"),
                ]),
            ]),
            frame("RowAudio", 315, 114, 275, 34, fill=BG_CANVAS, stroke=BORDER_HAIRLINE, stroke_w=1, children=[
                text("Audible Hazard Chime", 12, 9, size=12, color=TEXT_PRIMARY),
                frame("TglAudio", 215, 5, 50, 24, fill=SEM_CLEAR_DIM, stroke=SEM_CLEAR, stroke_w=1, children=[
                    text("ON", 0, 5, size=10, color=SEM_CLEAR, weight=700, mono=True, width=50, align="center"),
                ]),
            ]),
            frame("RowRetention", 20, 160, 570, 34, fill=BG_CANVAS, stroke=BORDER_HAIRLINE, stroke_w=1, children=[
                text("CSV Event Log Retention", 12, 9, size=12, color=TEXT_SECONDARY),
                text("30 DAYS  ·  MAX 50,000 ROWS", 340, 9, size=12, color=TEXT_PRIMARY, weight=600, mono=True, width=216, align="right"),
            ]),
        ],
    )

    # 4. Configuration & Wizard Lifecycle (y=644..860, h=216)
    sec_life = frame(
        "Set_Lifecycle",
        0,
        644,
        610,
        216,
        fill=BG_CHROME,
        children=[
            text("CONFIGURATION & FIRST-RUN WIZARD LIFECYCLE", 20, 18, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
            frame("ConfigPathWell", 20, 42, 570, 48, fill=BG_CANVAS, stroke=BORDER_HAIRLINE, stroke_w=1, children=[
                text(r"CONFIG: %AppData%\FireGuardAI\config.json", 12, 8, size=12, color=TEXT_PRIMARY, mono=True),
                text("firstRunComplete: true   ·   Last calibrated: 2026-12-22 20:51", 12, 28, size=10, color=SEM_CLEAR, mono=True),
            ]),
            frame("BtnRerunWizard", 20, 110, 224, 34, fill=BG_ELEVATED, stroke=BORDER_STRONG, stroke_w=1, children=[
                icon("probe-refresh", 12, 9, size=16, color=TEXT_PRIMARY, stroke_w=1.6),
                text("RE-RUN FIRST-RUN WIZARD", 36, 10, size=10, color=TEXT_PRIMARY, weight=600, mono=True),
            ]),
            frame("BtnResetDef", 254, 110, 146, 34, fill=BG_CANVAS, stroke=SEM_FIRE, stroke_w=1, children=[
                text("RESET DEFAULTS", 0, 10, size=10, color=SEM_FIRE, weight=600, mono=True, width=146, align="center"),
            ]),
            frame("BtnSaveReload", 410, 110, 180, 34, fill=ACCENT_NVIDIA, children=[
                text("APPLY & RELOAD ENGINE", 0, 10, size=10, color=BG_CANVAS, weight=700, mono=True, width=180, align="center"),
            ]),
            text("Applying backend or model changes reloads the inference session cleanly without losing camera selection.", 20, 162, size=12, color=TEXT_MUTED, width=570),
        ],
    )

    right_col = frame("SettingsRightCol", 830, 40, 610, 860, fill=BG_PANEL, children=[sec_models, sec_theme, sec_alerts, sec_life])

    return frame(
        "04_Settings_Hardware_Active",
        fx,
        fy,
        1440,
        900,
        fill=BG_CANVAS,
        children=[build_sidebar("settings"), top_strip, left_col, right_col],
    )


# ==============================================================================
# SCREEN 05: 05_Design_System_Spec (1440x900)
# ==============================================================================
def build_screen_05(fx: float, fy: float) -> dict:
    # Top Spec Header (h=56)
    header = frame(
        "SpecHeader",
        0,
        0,
        1440,
        56,
        fill=BG_CHROME,
        stroke=BORDER_HAIRLINE,
        stroke_sides=(0, 0, 1, 0),
        children=[
            brand_mark(20, 16),
            text("FIREGUARD AI V2  //  DESIGN SYSTEM SPECIFICATION BOARD", 56, 18, size=14, color=TEXT_PRIMARY, weight=600),
            text("CORNER RADIUS: 0PX STRICT  ·  NEUTRAL OBSIDIAN  ·  SWISS TECHNICAL GRID", 840, 21, size=10, color=ACCENT_NVIDIA, weight=600, mono=True, width=580, align="right"),
        ],
    )

    # QUADRANT 1 (0..720, 56..478): Color & Platform Token Architecture
    neutrals = [
        ("MATTE", BG_MATTE), ("CANVAS", BG_CANVAS), ("CHROME", BG_CHROME),
        ("PANEL", BG_PANEL), ("SURFACE", BG_SURFACE), ("ELEV", BG_ELEVATED),
        ("HAIRLINE", BORDER_HAIRLINE), ("STRONG", BORDER_STRONG),
    ]
    q1_nodes: list[dict] = [
        text("01 // COLOR ARCHITECTURE & SEMANTIC TOKENS", 24, 18, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
        text("NEUTRAL OBSIDIAN LUMINANCE SCALE (ZERO BLUE CHROMA)", 24, 42, size=10, color=TEXT_SECONDARY, weight=600, mono=True),
    ]
    for i, (nm, hx) in enumerate(neutrals):
        sx = 24 + i * 84
        q1_nodes.extend([
            rect(f"SwN_{nm}", sx, 62, 76, 48, fill=hx, stroke=BORDER_STRONG, stroke_w=1),
            text(nm, sx, 116, size=10, color=TEXT_PRIMARY, weight=600, mono=True),
            text(hx, sx, 130, size=10, color=TEXT_MUTED, mono=True),
        ])

    # Hardware Platform Accents
    q1_nodes.append(text("DYNAMIC HARDWARE PLATFORM ACCENTS", 24, 164, size=10, color=TEXT_SECONDARY, weight=600, mono=True))
    plats = [
        ("NVIDIA GREEN", ACCENT_NVIDIA, ACCENT_NVIDIA_DIM, "TensorRT / DirectML"),
        ("AMD RED", ACCENT_AMD, ACCENT_AMD_DIM, "Radeon / Ryzen"),
        ("INTEL BLUE", ACCENT_INTEL, ACCENT_INTEL_DIM, "OpenVINO / Arc / Xe"),
    ]
    for i, (pn, pxh, pdim, psub) in enumerate(plats):
        px = 24 + i * 228
        q1_nodes.append(
            frame(
                f"PlatSw_{i}",
                px,
                184,
                216,
                68,
                fill=pdim,
                stroke=pxh,
                stroke_w=1,
                children=[
                    rect(f"PlatBar_{i}", 0, 0, 4, 68, fill=pxh),
                    rect(f"PlatChip_{i}", 14, 14, 18, 18, fill=pxh),
                    text(pn, 40, 14, size=12, color=TEXT_PRIMARY, weight=700, mono=True),
                    text(pxh, 40, 32, size=10, color=pxh, weight=600, mono=True),
                    text(psub, 14, 50, size=10, color=TEXT_SECONDARY),
                ],
            )
        )

    # Semantic & FPS Threshold Bands
    q1_nodes.append(text("DETECTION SEMANTICS & FPS CHART THRESHOLD BANDS", 24, 274, size=10, color=TEXT_SECONDARY, weight=600, mono=True))
    sems = [
        ("FIRE", SEM_FIRE, SEM_FIRE_DIM, "Hazard"),
        ("SMOKE", SEM_SMOKE, SEM_SMOKE_DIM, "Plume"),
        ("CLEAR", SEM_CLEAR, SEM_CLEAR_DIM, "No Fire"),
        ("<5 FPS", FPS_CRIT, FPS_CRIT_BAND, "Critical"),
        ("5-30 FPS", FPS_WARN, FPS_WARN_BAND, "Caution"),
        (">=30 FPS", FPS_OK, FPS_OK_BAND, "Nominal"),
    ]
    for i, (sn, shx, sdim, ssub) in enumerate(sems):
        sx = 24 + i * 114
        q1_nodes.append(
            frame(
                f"SemSw_{i}",
                sx,
                294,
                104,
                96,
                fill=sdim,
                stroke=shx,
                stroke_w=1,
                children=[
                    rect(f"SemTop_{i}", 0, 0, 104, 18, fill=shx),
                    text(sn, 8, 28, size=12, color=shx, weight=700, mono=True),
                    text(shx, 8, 48, size=10, color=TEXT_PRIMARY, mono=True),
                    text(ssub, 8, 68, size=10, color=TEXT_SECONDARY),
                ],
            )
        )

    q1 = frame("Q1_Colors", 0, 56, 720, 422, fill=BG_PANEL, stroke=BORDER_HAIRLINE, stroke_sides=(0, 1, 1, 0), children=q1_nodes)

    # QUADRANT 2 (720..1440, 56..478): 6-Step Typography Scale & Tabular Proof
    type_rows = [
        ("T1", "Metric XL", 28, 600, True, "48.2 FPS", "28px Mono 600"),
        ("T2", "Screen Title", 20, 600, False, "Hardware & Engine Matrix", "20px Sans 600"),
        ("T3", "Panel Header", 14, 600, False, "Real-Time Inference Parameters", "14px Sans 600"),
        ("T4", "Body / Control", 13, 400, False, "Active webcam capability probe ready.", "13px Sans 400"),
        ("T5", "Telemetry Mono", 12, 500, True, "1920×1080  ·  18.4 ms  ·  FIRE 94%", "12px Mono 500"),
        ("T6", "Micro Eyebrow", 10, 600, False, "CAPABILITY PROBE // UPPERCASE +0.8PX", "10px Sans 600"),
    ]
    q2_nodes: list[dict] = [
        text("02 // TYPOGRAPHY SCALE (VERIFIED HOST FONTS: SEGOE UI + CASCADIA MONO)", 24, 18, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
    ]
    cur_y = 46
    for step, role, sz, wt, is_m, sample, meta in type_rows:
        row_h = 54 if sz >= 20 else 44
        q2_nodes.append(
            frame(
                f"TypeRow_{step}",
                24,
                cur_y,
                460,
                row_h,
                fill=BG_CANVAS,
                stroke=BORDER_HAIRLINE,
                stroke_w=1,
                children=[
                    text(step, 10, 8, size=10, color=ACCENT_NVIDIA, weight=700, mono=True),
                    text(meta, 10, 22, size=10, color=TEXT_MUTED, mono=True),
                    text(sample, 130, 8 if sz < 28 else 6, size=sz, color=TEXT_PRIMARY, weight=wt, mono=is_m, letter_spacing=0.8 if step == "T6" else None),
                ],
            )
        )
        cur_y += row_h + 8

    # Tabular-Nums Proof Column (x=500..696)
    q2_nodes.append(
        frame(
            "TabularProof",
            500,
            46,
            196,
            344,
            fill=BG_CHROME,
            stroke=BORDER_HAIRLINE,
            stroke_w=1,
            children=[
                text("TABULAR-NUMS PROOF", 14, 14, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
                text("Cascadia Mono (tnum)", 14, 34, size=12, color=TEXT_SECONDARY, mono=True),
                hline("TabDiv1", 14, 56, 168),
                text("48.20 FPS", 14, 70, size=20, color=FPS_OK, weight=600, mono=True),
                text("11.11 FPS", 14, 102, size=20, color=FPS_WARN, weight=600, mono=True),
                text("04.88 FPS", 14, 134, size=20, color=FPS_CRIT, weight=600, mono=True),
                hline("TabDiv2", 14, 174, 168),
                text("3840 × 2160", 14, 188, size=12, color=TEXT_DISABLED, mono=True),
                text("1920 × 1080", 14, 210, size=12, color=TEXT_PRIMARY, mono=True),
                text("1280 × 0720", 14, 232, size=12, color=ACCENT_NVIDIA, weight=700, mono=True),
                text("0640 × 0480", 14, 254, size=12, color=TEXT_SECONDARY, mono=True),
                hline("TabDiv3", 14, 282, 168),
                text("Zero horizontal digit jitter during 60Hz live telemetry ticks.", 14, 294, size=12, color=TEXT_MUTED, width=168),
            ],
        )
    )
    q2 = frame("Q2_Typography", 720, 56, 720, 422, fill=BG_PANEL, stroke=BORDER_HAIRLINE, stroke_sides=(0, 0, 1, 0), children=q2_nodes)

    # QUADRANT 3 (0..720, 478..900): 12-Icon Geometric Vector Matrix
    icon_list = [
        ("monitor-reticle", "Live Monitor"),
        ("camera-matrix", "Cameras"),
        ("telemetry-wave", "Telemetry"),
        ("hw-chip", "Hardware"),
        ("settings-sliders", "Settings"),
        ("flame-hazard", "Fire Hazard"),
        ("smoke-plume", "Smoke Plume"),
        ("power-discharge", "Power / DC"),
        ("gpu-dedicated", "Dedicated GPU"),
        ("probe-refresh", "Device Probe"),
        ("snapshot-shutter", "Snapshot"),
        ("lock-unsupported", "Locked Mode"),
    ]
    q3_nodes: list[dict] = [
        text("03 // 12-ICON GEOMETRIC VECTOR GRID (24×24 · 2PX STROKE · SQUARE CAP · MITER JOIN)", 24, 18, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
    ]
    for idx, (ik, ilabel) in enumerate(icon_list):
        col = idx % 4
        row = idx // 4
        ix = 24 + col * 170
        iy = 48 + row * 116
        ic_color = SEM_FIRE if ik == "flame-hazard" else SEM_SMOKE if ik == "smoke-plume" else ACCENT_NVIDIA if ik in ("monitor-reticle", "gpu-dedicated", "power-discharge") else TEXT_DISABLED if ik == "lock-unsupported" else TEXT_PRIMARY
        q3_nodes.append(
            frame(
                f"IconTile_{ik}",
                ix,
                iy,
                158,
                104,
                fill=BG_CANVAS,
                stroke=BORDER_HAIRLINE,
                stroke_w=1,
                children=[
                    # Subtle 36x36 blueprint box around icon
                    frame(f"GridBox_{ik}", 61, 14, 36, 36, fill=BG_CHROME, stroke=BORDER_HAIRLINE, stroke_w=1, children=[
                        icon(ik, 6, 6, size=24, color=ic_color, stroke_w=1.8),
                    ]),
                    text(ilabel, 0, 60, size=12, color=TEXT_PRIMARY, weight=600, width=158, align="center"),
                    text(ik, 0, 78, size=10, color=TEXT_MUTED, mono=True, width=158, align="center"),
                ],
            )
        )
    q3 = frame("Q3_Icons", 0, 478, 720, 422, fill=BG_PANEL, stroke=BORDER_HAIRLINE, stroke_sides=(0, 1, 0, 0), children=q3_nodes)

    # QUADRANT 4 (720..1440, 478..900): Strict 0px Component Kit & v1 Slop vs v2 Engineered
    q4_nodes: list[dict] = [
        text("04 // STRICT 0PX COMPONENT STATES & V1 SLOP VS V2 ENGINEERED AUDIT", 24, 18, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
        # Buttons row
        frame("SpecBtnPri", 24, 46, 152, 32, fill=ACCENT_NVIDIA, children=[
            text("PRIMARY ACTION", 0, 9, size=10, color=BG_CANVAS, weight=700, mono=True, width=152, align="center"),
        ]),
        frame("SpecBtnSec", 188, 46, 152, 32, fill=BG_ELEVATED, stroke=BORDER_STRONG, stroke_w=1, children=[
            text("SECONDARY CTRL", 0, 9, size=10, color=TEXT_PRIMARY, weight=600, mono=True, width=152, align="center"),
        ]),
        frame("SpecBtnDan", 352, 46, 136, 32, fill=SEM_FIRE_DIM, stroke=SEM_FIRE, stroke_w=1, children=[
            text("STOP / HAZARD", 0, 9, size=10, color=SEM_FIRE, weight=700, mono=True, width=136, align="center"),
        ]),
        frame("SpecBBoxTag", 500, 46, 196, 32, fill=BG_MATTE, stroke=SEM_FIRE, stroke_w=2, children=[
            frame("SpecTagIn", 0, 0, 82, 20, fill=SEM_FIRE, children=[
                text("FIRE 94%", 6, 3, size=12, color="#FFFFFF", weight=700, mono=True),
            ]),
            text("0px BBox", 94, 10, size=10, color=TEXT_MUTED, mono=True),
        ]),
        # Disabled Resolution Cell specimen
        frame("SpecDisabledRes", 24, 90, 672, 42, fill=BG_DISABLED, stroke=BORDER_HAIRLINE, stroke_w=1, children=[
            icon("lock-unsupported", 14, 13, size=16, color=TEXT_DISABLED, stroke_w=1.6),
            text("3840 × 2160  ·  4K UHD", 42, 13, size=12, color=TEXT_DISABLED, mono=True),
            text("—  /  —", 286, 13, size=12, color=TEXT_DISABLED, mono=True),
            frame("SpecUnsupTag", 494, 8, 166, 26, fill=BG_CANVAS, stroke=BORDER_HAIRLINE, stroke_w=1, children=[
                text("UNSUPPORTED BY DEVICE", 0, 6, size=10, color=TEXT_DISABLED, weight=600, mono=True, width=166, align="center"),
            ]),
        ]),
        # v1 Slop vs v2 Engineered Audit Table (y=148..396)
        frame(
            "SlopAuditHeader",
            24,
            148,
            672,
            28,
            fill=BG_SURFACE,
            stroke=BORDER_HAIRLINE,
            stroke_w=1,
            children=[
                text("DIMENSION", 12, 7, size=10, color=TEXT_MUTED, weight=600, letter_spacing=0.8),
                text("V1 AI SLOP (BANNED)", 152, 7, size=10, color=SEM_FIRE, weight=700, letter_spacing=0.8),
                text("V2 ENGINEERED (ENFORCED)", 416, 7, size=10, color=SEM_CLEAR, weight=700, letter_spacing=0.8),
            ],
        ),
    ]

    comparisons = [
        ("Geometry", "Rounded cards & pills (6–17px)", "Strict 0px corners + 1px hairlines"),
        ("Camera Feed", "FPS HUD & badges over video", "100% clean feed + 0px BBoxes only"),
        ("FPS Telemetry", "Static number card only", "External 3-zone line chart (<5/30)"),
        ("Navigation", "64px text navbar + 324px pill", "220px left sidebar + crisp vectors"),
        ("Resolutions", "3 fixed tensor pills only", "10-tier probe (4K->320p) + lock"),
        ("Surface Tone", "Blue-tinted cards + glow borders", "Neutral obsidian + tabular mono"),
    ]
    for i, (dim, v1s, v2s) in enumerate(comparisons):
        cy = 176 + i * 36
        q4_nodes.append(
            frame(
                f"CmpRow_{i}",
                24,
                cy,
                672,
                36,
                fill=BG_CANVAS if i % 2 == 0 else BG_CHROME,
                stroke=BORDER_HAIRLINE,
                stroke_sides=(0, 1, 1, 1),
                children=[
                    text(dim, 12, 10, size=12, color=TEXT_PRIMARY, weight=600),
                    text(v1s, 152, 10, size=12, color=TEXT_MUTED),
                    text(v2s, 416, 10, size=12, color=TEXT_PRIMARY, weight=500),
                ],
            )
        )

    q4 = frame("Q4_ComponentsAudit", 720, 478, 720, 422, fill=BG_PANEL, children=q4_nodes)

    return frame("05_Design_System_Spec", fx, fy, 1440, 900, fill=BG_CANVAS, children=[header, q1, q2, q3, q4])


# ==============================================================================
# ASSET PREPARATION & 2-PASS FIGCRAFT BUILD + EXPORT PIPELINE
# ==============================================================================
def ensure_nofire_sample() -> Path:
    """Crops the clean left warehouse aisle (zero fire/smoke) from sample_fire_industrial.jpg."""
    ASSETS_DIR.mkdir(parents=True, exist_ok=True)
    if not SAMPLE_FIRE_IMG.exists():
        raise FileNotFoundError(f"Missing sample media: {SAMPLE_FIRE_IMG}")
    im = Image.open(SAMPLE_FIRE_IMG)
    # Left warehouse racks & aisle (exact 16:9 crop: 608x342 from (0, 210) -> clean industrial scene)
    crop = im.crop((0, 210, 608, 552))
    crop.save(SAMPLE_NOFIRE_IMG, quality=95)
    return SAMPLE_NOFIRE_IMG


def find_node_id_by_path(spec_node: dict, result_node: dict, target_name: str) -> int | None:
    if spec_node.get("name") == target_name:
        return result_node.get("id")
    spec_children = spec_node.get("children") or []
    res_children = result_node.get("children") or []
    for sc, rc in zip(spec_children, res_children):
        found = find_node_id_by_path(sc, rc, target_name)
        if found is not None:
            return found
    return None


def run_cmd(args: list[str]) -> subprocess.CompletedProcess:
    res = subprocess.run(args, capture_output=True, text=True)
    if res.returncode != 0:
        print("COMMAND FAILED:", " ".join(args), file=sys.stderr)
        print("STDOUT:", res.stdout, file=sys.stderr)
        print("STDERR:", res.stderr, file=sys.stderr)
        raise SystemExit(res.returncode)
    return res


def main() -> None:
    EXPORTS_DIR.mkdir(parents=True, exist_ok=True)
    nofire_img = ensure_nofire_sample()
    print(f"Prepared clean NO-FIRE warehouse sample: {nofire_img}")

    # Arrange 5 frames in a clean 3+2 Swiss board grid for crisp Overview rendering
    frames = [
        build_screen_01(0, 0),
        build_screen_02(1520, 0),
        build_screen_03(3040, 0),
        build_screen_04(0, 980),
        build_screen_05(1520, 980),
    ]
    step1_cmds = [{"command": "node.create", "params": f} for f in frames]
    STEP1_JSON.write_text(json.dumps(step1_cmds, indent=2), encoding="utf-8")
    print(f"Wrote {STEP1_JSON} ({len(step1_cmds)} top-level frames)")

    # Pass 1: Build vector structure into FireGuard_UI_v2.figcraft
    res1 = run_cmd([str(FIGCRAFT_CLI), "run", str(STEP1_JSON), "--out", str(OUT_FIGCRAFT)])
    lines = [json.loads(line) for line in res1.stdout.strip().splitlines() if line.strip()]
    assert len(lines) == len(frames), f"Expected {len(frames)} step results, got {len(lines)}"

    # Locate exact node IDs of the two camera feed image targets
    fire_target_id = find_node_id_by_path(frames[1], lines[1]["result"], "CamFeed_Screen02_Fire")
    nofire_target_id = find_node_id_by_path(frames[2], lines[2]["result"], "CamFeed_Screen03_NoFire")
    assert fire_target_id is not None, "Could not find CamFeed_Screen02_Fire ID"
    assert nofire_target_id is not None, "Could not find CamFeed_Screen03_NoFire ID"
    print(f"Resolved camera image targets: Fire={fire_target_id}, NoFire={nofire_target_id}")

    # Pass 2: Embed real camera imagery via image.place
    step2_cmds = [
        {
            "command": "image.place",
            "params": {"path": str(SAMPLE_FIRE_IMG), "target": fire_target_id, "mode": "fill"},
        },
        {
            "command": "image.place",
            "params": {"path": str(nofire_img), "target": nofire_target_id, "mode": "fill"},
        },
    ]
    STEP2_JSON.write_text(json.dumps(step2_cmds, indent=2), encoding="utf-8")
    run_cmd([
        str(FIGCRAFT_CLI),
        "run",
        "--in", str(OUT_FIGCRAFT),
        str(STEP2_JSON),
        "--out", str(OUT_FIGCRAFT),
        "--in-place",
    ])
    print(f"Embedded real camera imagery into {OUT_FIGCRAFT}")

    # Export all 5 screens at 1x (exact 1440x900 crisp PNGs) + Overview board
    frame_names = [f["name"] for f in frames]
    for fname in frame_names:
        out_png = EXPORTS_DIR / f"{fname}.png"
        run_cmd([
            str(FIGCRAFT_CLI),
            "export",
            "--out", str(out_png),
            "--node", fname,
            "--scale", "1",
            str(OUT_FIGCRAFT),
        ])
        print(f"Exported {out_png}")

    overview_png = EXPORTS_DIR / "FigCraft_v2_Overview.png"
    run_cmd([
        str(FIGCRAFT_CLI),
        "render",
        "--out", str(overview_png),
        "--scale", "0.5",
        str(OUT_FIGCRAFT),
    ])
    print(f"Rendered {overview_png}")
    print("ALL FIREGUARD AI V2 EXPORTS COMPLETE.")


if __name__ == "__main__":
    main()
