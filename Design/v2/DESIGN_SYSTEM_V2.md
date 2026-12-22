# FireGuard AI v2 — Industrial Design System & UI Architecture Spec

**Target Platform:** Windows 10/11 Desktop (C# WPF + FigCraft Vector Prototype)  
**Domain:** Mission-Critical Computer Vision Fire & Smoke Detection (YOLO26m · TensorRT / DirectML / OpenVINO / CPU)  
**Design Archetype:** Swiss Technical Grid × Broadcast/NVR Control Room (IBM Carbon, Palantir Blueprint, DaVinci Resolve, Frigate NVR, Milestone XProtect, Teenage Engineering)  
**Master Design Canvas:** `1440 × 900 px` (16:10 desktop baseline; scales cleanly to 1920×1080)

---

## 1. Slop vs. Engineered Pro UI Audit

### 1.1 Exact Flaws Diagnosed in v1 Exports
Audit of `Design/exports/01_Dashboard_NVIDIA_Green.png` and `04_Hardware_Engine_Settings.png`:

| # | v1 Flaw Observed | Why It Fails (AI Slop Diagnosis) | v2 Engineered Replacement |
|---|---|---|---|
| 1 | **Rounded corners & pills everywhere** (`cornerRadius: 6–17` on cards, buttons, tabs, viewport, hardware pill, status badges, bbox tags) | Bubbly SaaS/Dribbble look destroys technical authority and wastes pixel alignment in dense monitoring grids. | **Strict `cornerRadius: 0` globally.** Sharp architectural 90° geometry across all containers, controls, badges, and bounding boxes. |
| 2 | **64px top navbar with text-only tabs & giant 324px hardware pill** | Wastes vertical viewport space; lacks icon-based scannability; crowds navigation, theme pills, and hardware info into one noisy strip. | **Dedicated `220px` Left Navigation Sidebar** with crisp `20×20` geometric stroke icons, `2px` active accent rail, and bottom hardware/power footer. |
| 3 | **Telemetry HUD plastered over camera preview** (`48.2 FPS / 18.4 ms` card top-left + `CAM-01 · 1280×720` pill top-right) | Occludes live surveillance pixels and duplicates metrics already shown in right-side KPI cards. | **100% clean camera viewport.** Zero FPS/Active/Idle overlays on video; ONLY sharp 2px bounding boxes + minimal class/confidence tabs. All telemetry sits outside the frame. |
| 4 | **Static FPS number only — no performance timeline** | Operators cannot detect thermal throttling, frame drops, or inference stalls over time. | **External Real-Time FPS Line Chart** docked below the viewport with explicit `<5` Red / `5–30` Yellow / `>=30` Green threshold bands. |
| 5 | **Single font (`Inter`), half-pixel sizes (`10.5`, `11.5`, `12.5`), no monospace** | Numeric readouts jitter horizontally during live updates; flat hierarchy between labels, prose, and telemetry values. | **Dual-font pairing:** UI Sans (`Inter` / `Segoe UI Variable`) + Monospace `tabular-nums` (`Cascadia Mono` / `Consolas`) on a strict 6-step integer scale. |
| 6 | **Bluish Tailwind dark grays (`#12161D`, `#1A202B`), glowing card borders, 3px vertical bars, 2px top laser line** | Blue-tinted dark surfaces bias visual perception of fire/smoke colorimetry; glowing borders scream generic AI template. | **True neutral obsidian grays (`#09090B`–`#1E1E22`)** + `1px` hairline structural dividers (`#242428`), matching DaVinci Resolve neutral grading rooms. |
| 7 | **Bloated SaaS feature cards on Screen 04 + mixed Indonesian/English + contradictory mock counts** (`fire (0)` filter vs `FIRE DETECTIONS: 1`) | Marketing copy wastes space instead of exposing dense hardware/power/camera controls; inconsistent copy and numbers break credibility. | **Compact architectural tables & matrices**, 100% consistent English technical copy, and mathematically consistent mock telemetry across every panel. |

### 1.2 Hard Banned Anti-Patterns (Zero Exceptions)
- **NO** `cornerRadius > 0` on any panel, card, button, tab, input, dropdown, badge, chart bar, tooltip, or bounding-box label (`cornerRadius: 0` everywhere).
- **NO** pill badges (`radius: 999` / `radius: 17`), pulsing status dots, neon outer glows, drop shadows, or glassmorphism (`backdrop-filter: blur`).
- **NO** floating HUD cards, FPS readouts, Active/Idle badges, or camera-info pills drawn inside the camera video viewport.
- **NO** top navigation bar; primary navigation lives exclusively in the left sidebar.
- **NO** card-inside-card nesting or floating rounded cards with arbitrary 16px gaps — use edge-to-edge docked panes divided by crisp `1px` hairlines.
- **NO** multi-sentence marketing descriptions inside hardware/engine selectors.

---

## 2. Color System

### 2.1 Neutral Obsidian Surface Hierarchy (Zero Blue Chroma Tint)
Pure neutral luminance steps ensure fire (`#FF3B30`) and smoke (`#A855F7`) render accurately without cool-slate color cast.

| Token | Hex | Luminance Step | Usage |
|---|---|---|---|
| `bg.matte` | `#050506` | Base 0 | Camera viewport letterbox / video canvas matte |
| `bg.canvas` | `#09090B` | Base 1 | Application root background & recessed chart/table wells |
| `bg.chrome` | `#0D0D0F` | Base 2 | Left sidebar (`220px`) & top `40px` context strip |
| `bg.panel` | `#111113` | Base 3 | Primary docked workspace panes & inspector rail |
| `bg.surface` | `#17171A` | Base 4 | Interactive rows, active nav row, input fields, KPI cells |
| `bg.elevated` | `#1E1E22` | Base 5 | Hovered controls, table headers, secondary buttons |
| `bg.disabled` | `#0C0C0E` | Recessed | Unsupported resolution rows / unavailable hardware states |

### 2.2 Hairline Structural Borders
No shadows in dark mode; spatial separation is strictly `1px` crisp structural lines.

| Token | Hex | Usage |
|---|---|---|
| `border.hairline` | `#242428` | Primary pane dividers, sidebar right rule, table row separators |
| `border.strong` | `#34343B` | Input borders, button borders, chart frame, inactive segmented borders |
| `border.focus` | `#52525C` | Hovered borders, neutral focused controls |

### 2.3 Text & Icon Contrast Hierarchy (WCAG Verified)

| Token | Hex | Contrast vs `#111113` | Usage |
|---|---|---|---|
| `text.primary` | `#F4F4F5` | `17.5:1` (AAA) | Primary titles, active nav text/icons, live metric values |
| `text.secondary` | `#A1A1AA` | `7.3:1` (AAA) | Inactive nav labels, table body text, parameter labels |
| `text.muted` | `#82828C` | `4.9:1` (AA) | Section eyebrows, chart axes, secondary metadata, timestamps |
| `text.disabled` | `#52525B` | `2.4:1` (Intentional) | Disabled/unsupported resolution rows & unavailable SDK controls |

### 2.4 Hardware Platform Accents (Dynamic Auto-Detect or Manual Override)
Restraint rule: platform accent is used ONLY on the `2px` active sidebar rail, primary CTA button fill, active segment/toggle highlight, focused input border, and active hardware badge strip — **never** full-card glowing borders.

| Platform | Primary Accent | Dim Tint Fill (`8–12%`) | Foreground on Primary | Usage |
|---|---|---|---|---|
| **NVIDIA** | `#76B900` | `#162105` | `#09090B` (Bold) | RTX/GTX TensorRT & DirectML active theme |
| **AMD** | `#ED1C24` | `#26090B` | `#FFFFFF` (Bold) | Radeon / Ryzen DirectML & CPU active theme |
| **Intel** | `#0071C5` | `#061829` | `#FFFFFF` (Bold) | Arc / Iris Xe / Core OpenVINO active theme |

### 2.5 Semantic Detection & Alert Colors

| Token | Hex | Dim Tint Fill | Usage |
|---|---|---|---|
| `semantic.fire` | `#FF3B30` | `#2A0B0A` | Fire bounding box (`2px`), Fire status banner, Fire KPI/tag |
| `semantic.smoke` | `#A855F7` | `#1F102E` | Smoke bounding box (`2px`), Smoke KPI/tag |
| `semantic.light` | `#F59E0B` | `#241A06` | Non-hazard bright light filter class (optional) |
| `semantic.nonfire` | `#71717A` | `#1A1A1E` | Neutral non-fire filter class |
| `semantic.clear` | `#22C55E` | `#0A2114` | `STATUS: CLEAR` nominal detection bar & supported probe checkmark |

### 2.6 Real-Time FPS Line Chart Threshold Colors (Mandatory)

| Zone | Threshold | Line / Text Hex | Band Fill Hex | Reference Label |
|---|---|---|---|---|
| **Critical / Stalled** | `< 5 FPS` | `#EF4444` | `#240D0F` (`rgba(239,68,68,0.12)`) | `CRIT <5` |
| **Caution / Degraded** | `5 – 30 FPS` | `#EAB308` | `#211B09` (`rgba(234,179,8,0.10)`) | `WARN 5-30` |
| **Nominal / Real-Time** | `>= 30 FPS` | `#22C55E` | `#0B2013` (`rgba(34,197,94,0.10)`) | `OK >=30` |

---

## 3. Typography System

### 3.1 Font Pairing (Verified Installed on This Windows Host & WPF)
> **Host Font Check:** `Inter` and `IBM Plex` are **not** installed locally on this Windows host; use verified installed faces below to prevent missing-font fallback in FigCraft CLI and WPF.
- **UI Sans-Serif (`font.sans`):** `"Segoe UI"` (or `"Segoe UI Variable Text"` / `"Roboto"` — all natively installed on Windows 11).
- **Telemetry & Data Monospace (`font.mono`):** `"Cascadia Mono"` (fallback `"Consolas"` — both natively installed on Windows 11).
  - Mandatory numeric alignment: `tabular-nums` (WPF: `Typography.NumeralAlignment="Tabular"`). Zero horizontal jitter on live FPS, latency, timestamps, and resolution tables.

### 3.2 Strict 6-Step Type Scale (Integer Pixels Only)

| Step | Role | Family | Size / Line-Height | Weight | Tracking | Casing | Usage |
|---|---|---|---|---|---|---|---|
| **T1** | `Metric XL` | `font.mono` | `28px` / `32px` | `600` (SemiBold) | `-0.5px` | Numeric | External FPS readout (`48.2`), primary KPI values |
| **T2** | `Screen Title` | `font.sans` | `20px` / `26px` | `600` (SemiBold) | `-0.3px` | Title Case | Wizard step titles, Settings/Matrix page titles |
| **T3** | `Panel Header` | `font.sans` | `14px` / `20px` | `600` (SemiBold) | `0px` | Title Case | Section headers, right-rail module titles |
| **T4** | `Body / Control` | `font.sans` | `13px` / `18px` | `400` / `500` | `0px` | Sentence | Sidebar links, buttons, inputs, settings labels, dropdowns |
| **T5** | `Telemetry / Code` | `font.mono` | `12px` / `16px` | `500` (Medium) | `0px` | Exact | Resolutions (`3840×2160`), `18.4 ms`, timestamps, bbox tags (`FIRE 94%`), chart axes |
| **T6** | `Micro / Eyebrow` | `font.sans` | `10px` / `14px` | `600` (SemiBold) | `+0.8px` | `UPPERCASE` | Eyebrow section headers (`TELEMETRY`, `CAPABILITY PROBE`), table column headers, `0px` status tags |

### 3.3 Hierarchy & Copy Discipline
- Separate section eyebrows (`T6`, `#82828C`, uppercase) from values (`T1`/`T5`, `#F4F4F5`) by luminance + family contrast, never by oversized padding.
- **100% English technical terminology** across all 5 screens for consistency (`Live Monitor`, `Cameras & Res`, `Settings & HW`, `Setup Wizard`).
- Compact control heights: Primary buttons `32px`, dense toolbar/table buttons `26px`, input fields `32px`, matrix table rows `36px`, log rows `28px`.

---

## 4. Layout Grid, Left Sidebar & Geometric Iconography

### 4.1 Master 1440×900 Structural Shell (Screens 02, 03, 04)
- **Spatial Grid:** `4px` micro-unit, `8px` base increment (`8 / 12 / 16 / 20 / 24px`).
- **Edge-to-Edge Docking:** Zero outer canvas margin around the app shell; panes share `1px #242428` dividers.
- **Coordinates:**
  - **Left Sidebar:** `x=0, y=0, w=220, h=900` (`#0D0D0F`, right border `1px #242428`).
  - **Top Utility Strip (NOT a navbar):** `x=220, y=0, w=1220, h=40` (`#0D0D0F`, bottom border `1px #242428`). Displays breadcrumb (`LIVE MONITOR // CAM-01`), hardware accelerator tag (`DIRECTML`), and right-aligned utility actions (`SNAPSHOT [S]`, `STOP FEED`).
  - **Active Workspace Stage:** `x=220, y=40, w=1220, h=860` (`#09090B` base with `#111113` docked panes).

### 4.2 Left Sidebar Blueprint (`w=220, h=900`)
1. **Brand Header (`y=0..56`, `h=56`, bottom border `1px #242428`):**
   - Sharp `24×24` vector brand mark (`x=16, y=16`): geometric outer reticle square + inner angular flame diamond (`#FF3B30` / `#F4F4F5` — zero crude ellipses!).
   - `FIREGUARD AI` (`x=48, y=14`, `13px` 700 Sans, tracking `+0.8px`, `#F4F4F5`).
   - `V2.0 // YOLO26M` (`x=48, y=31`, `10px` 500 Mono, `#82828C`).
2. **Primary Navigation (`y=68..312`):**
   - Eyebrow `WORKSPACE` (`x=16, y=68`, `T6`).
   - 5 primary nav rows (`h=40` each, full `220px` width, `cornerRadius: 0`):
     - `Live Monitor` (`y=88`) — icon: `monitor-reticle`
     - `Cameras` (`y=128`) — icon: `camera-matrix`
     - `Telemetry` (`y=168`) — icon: `telemetry-wave`
     - `Hardware` (`y=208`) — icon: `hw-chip`
     - `Settings` (`y=248`) — icon: `settings-sliders`
   - **Active Row State:** Fill `#17171A`, left `2px × 40px` solid platform accent rail (`x=0`), icon (`x=18`, `20×20`) in `#F4F4F5`, label (`x=48`, `T4` 500) in `#F4F4F5`.
   - **Inactive Row State:** Transparent fill, icon in `#82828C`, label in `#A1A1AA`.
3. **System Hardware & Power Footer (`y=756..900`, `h=144`, top border `1px #242428`):**
   - Eyebrow `ACTIVE PROFILE` (`x=16, y=768`, `T6`).
   - Hardware line: `RTX 2060 SUPER` (`T5` `#F4F4F5`, `x=16, y=786`) + `dGPU: YES · DirectML` (`11px` Mono `#82828C`, `x=16, y=804`).
   - Power/Discharge line: `PWR: AC PERFORMANCE` (`11px` Mono `#22C55E`, `x=16, y=824`).
   - **Sharp Accent Switcher (`x=16, y=852, w=188, h=28`):** 4 flush sharp segments (`AUTO | NV | AMD | INT`), `1px #34343B` border, `0px` radius; active segment filled with platform accent.

### 4.3 Geometric Vector Iconography Standard
- **Master Artboard:** `24×24 px` viewBox, scaled to `20×20 px` in sidebar, `16×16 px` in dense controls/tables.
- **Stroke Style:** `1.75px` (at 20px) / `2px` (at 24px) centered stroke; **`stroke-linecap="square"` and `stroke-linejoin="miter"`** (sharp industrial geometry matching `cornerRadius: 0`).
- **Grid Rules:** Integer coordinates only, `2px` safe padding perimeter, `>=2px` internal gap between parallel strokes, balanced optical weight.

#### Required 12-Icon Geometric Inventory (Constructible with Sharp Primitives/Paths)
| # | Icon Name | Context | Geometric Construction (24×24 Grid) |
|---|---|---|---|
| 1 | `monitor-reticle` | Sidebar: Live Monitor | Four 5px corner brackets at `(3,3)`, `(21,3)`, `(3,21)`, `(21,21)` + centered `6×6` crosshair square. |
| 2 | `camera-matrix` | Sidebar: Cameras | Sharp `18×14` rectangular lens housing `(3,5)` + centered `6×6` square aperture + top viewfinder notch `(9,3,6,2)`. |
| 3 | `telemetry-wave` | Sidebar: Telemetry | Sharp axes L-frame `(3,4 → 3,20 → 21,20)` + angular polyline pulse `(5,16 → 9,14 → 12,8 → 16,12 → 20,6)`. |
| 4 | `hw-chip` | Sidebar: Hardware | Centered `12×12` die square `(6,6)` + inner `4×4` core + 2 short 3px pins extending from each of the 4 sides. |
| 5 | `settings-sliders` | Sidebar: Settings | 3 horizontal `18px` rails at `y=6, 12, 18` with sharp `4×4` square nodes at `x=7, 15, 10`. |
| 6 | `flame-hazard` | Brand & Fire Status | Angular geometric diamond-chevron flame (outer 5-vertex polygon + inner inverted triangle cutout — zero circles). |
| 7 | `smoke-plume` | Smoke Detection | 3 staggered horizontal stepped crisp bars rising upward (industrial hazard glyph). |
| 8 | `power-discharge` | Wizard / Power Profile | Sharp angular lightning bolt polygon `(13,2 → 5,13 → 11,13 → 10,22 → 19,10 → 13,10)`. |
| 9 | `gpu-dedicated` | Wizard / dGPU Check | Sharp PCIe board rectangle `(3,6,18,12)` + left bracket fin `(3,4..20)` + two `4×4` square fan hubs + bottom edge notches. |
| 10 | `probe-refresh` | Camera Probe Button | Open square loop `(4,4..20,20)` with crisp 45° triangular arrowhead at top-right. |
| 11 | `snapshot-shutter` | Top Strip Snapshot | Outer `18×16` frame `(3,4)` + centered `8×8` aperture square + top-right `2×2` tally square. |
| 12 | `lock-unsupported` | Disabled Resolution Row | Sharp `12×9` padlock body `(6,11)` + rectangular shackle `(8,5,8,6)` + diagonal slash for unsupported mode. |

---

## 5. Screen-by-Screen UX Blueprints (5 FigCraft v2 Frames, 1440×900)

All 5 screens use `cornerRadius: 0`, neutral obsidian layers, `Segoe UI` / `Roboto` + `Cascadia Mono`, and internally consistent mock data (NVIDIA `#76B900` default active theme unless showing multi-platform swatches).

### Screen 01: `01_FirstRun_Hardware_Wizard` (One-Time First-Run Hardware & Discharge Setup)
- **Purpose:** Runs once on first launch, saves auto-configured backend & power profile to `config.json`, never nags again (re-accessible later from Sidebar / Settings).
- **Layout:** Centered sharp architectural window `1160×740` (`x=140, y=80`, `#111113`, `1px #34343B` border) over `#09090B` subtle technical grid backdrop.
- **Structure:**
  - **Header (`h=56`, bottom hairline):** Sharp FireGuard logo mark + `FIRST-RUN SYSTEM CALIBRATION` (`T3`) + right tag `ONE-TIME SETUP · SAVED TO CONFIG.JSON` (`T6` `#82828C`).
  - **Left Stepper Rail (`w=280`, right hairline `#242428`):** 4 numbered vertical steps:
    1. `01 / HARDWARE PROBE` (Completed — green check)
    2. `02 / DEDICATED GPU` (Completed — green check)
    3. `03 / POWER & DISCHARGE` (Active — `2px` `#76B900` left rail, `#17171A` fill)
    4. `04 / AUTO-CONFIGURED ENGINE` (Ready preview)
  - **Right Configuration Stage (`w=880`, stacked sharp sections with `1px` dividers):**
    - **Section A — Detected Host Hardware (`h=112`):** 3-column hairline-divided table showing probed `CPU: AMD Ryzen 3 3300X (4C/8T)`, `GPU: NVIDIA GeForce RTX 2060 SUPER (8 GB VRAM)`, `RUNTIMES: DirectML ✓ · CUDA/TRT ✓ · OpenVINO ✓`.
    - **Section B — Dedicated GPU Selection (`h=116`):** Explicit binary architectural selector (`[■] YES — DEDICATED GPU PRESENT` selected with `#76B900` `2px` top/left accent vs `[ ] NO — INTEGRATED GPU / CPU ONLY`), with crisp 1-line technical consequence for each.
    - **Section C — Power & Battery Discharge Profile (`h=168`):** 3-column sharp matrix (`0px` cells, `1px` dividers):
      1. `AC / MAX PERFORMANCE` *(Selected)* — `TARGET: UNLIMITED FPS · FP16/DML · FULL GPU CLOCK`
      2. `BALANCED / HYBRID` — `TARGET: 30 FPS CAP · ADAPTIVE POLLING · MED WATTAGE`
      3. `BATTERY / LOW DISCHARGE` — `TARGET: 15 FPS CAP · OPENVINO/CPU · MIN BATTERY DRAIN`
    - **Section D — Auto-Configured Output Preview (`h=144`, `#0D0D0F` inset well):** Monospace summary block showing resolved config: `ENGINE: ONNX DirectML (FP32/FP16 Auto)` · `DEVICE: RTX 2060 SUPER` · `FPS CEILING: UNLIMITED` · `THEME: NVIDIA (#76B900)` · `PERSISTENCE: config.json (First-Run Complete)`.
  - **Footer (`h=64`, top hairline):** Left note `All settings remain editable anytime under Settings & HW.` + Right buttons: `RE-SCAN HARDWARE` (secondary `#1E1E22` sharp) + `SAVE CONFIG & LAUNCH MONITOR →` (primary `#76B900` fill, `#09090B` 700 text).

### Screen 02: `02_Live_Monitor_NVIDIA` (Clean Viewport + External Real-Time FPS Line Chart)
- **Shell:** `220px` Left Sidebar (`Live Monitor` active) + `40px` Top Utility Strip (`LIVE MONITOR // CAM-01 · 1280×720` | right buttons `SNAPSHOT [S]` & `STOP FEED`).
- **Workspace Split (`x=220..1440, y=40..900`):**
  - **Left Primary Column (`w=860`, `x=220..1080`):**
    1. **100% CLEAN Camera Viewport (`w=860, h=540`, `y=40..580`, `#050506` matte):**
       - **STRICT RULE:** ZERO FPS overlays, ZERO Active/Idle badges, ZERO camera resolution pills, ZERO backend text inside this `860×540` rectangle.
       - Inside the video frame: embedded real `Assets/SampleMedia/sample_fire_industrial.jpg` (or crisp dark scene fallback) + ONLY crisp `2px` sharp `0px`-radius bounding boxes (`#FF3B30` Fire + `#A855F7` Smoke) with flush `0px`-radius solid micro-tags (`FIRE 94%`, `SMOKE 87%` in `T5` Mono bold).
    2. **Clean Detection Status & Source Bar (`w=860, h=48`, `y=580..628`, `#111113`, top/bottom `1px #242428`):**
       - Left: Sharp solid status block (`#2A0B0A` fill, `3px` `#FF3B30` left bar): `FIRE ALERT ACTIVE — 1 FIRE · 1 SMOKE` (clean external fire status!).
       - Right: Compact source tabs (`WEBCAM 0` active | `VIDEO` | `IMAGE` | `RTSP`), `28px` high, `0px` radius.
    3. **External Real-Time FPS Line Chart Pane (`w=860, h=272`, `y=628..900`, `#0D0D0F`):**
       - Header (`h=40`): Eyebrow `REAL-TIME INFERENCE THROUGHPUT (60S WINDOW)` + live tabular readout `48.2 FPS` (`T1` `#22C55E`) + `18.4 ms` + `MIN 4.1 · AVG 36.8 · MAX 52.4` (`T5` Mono `#A1A1AA`).
       - Plot Area (`x=272..1056, y=680..864`, `#09090B`, `1px #242428`):
         - 3 horizontal threshold zone bands:
           - Top band (`30–60 FPS`): `#0B2013` fill + dashed `#22C55E` line at `30 FPS`
           - Mid band (`5–30 FPS`): `#211B09` fill + dashed `#EAB308` line at `5 FPS`
           - Bottom band (`0–5 FPS`): `#240D0F` fill (`< 5 FPS` Critical Zone)
         - Y-axis mono ticks (`60`, `30`, `15`, `5`, `0`); X-axis mono ticks (`-60s`, `-45s`, `-30s`, `-15s`, `NOW`).
         - Realistic multi-zone polyline trace demonstrating all 3 threshold colors (e.g., brief startup dip `<5 FPS` in `#EF4444`, ramp through `5–30 FPS` in `#EAB308`, steady `44–50 FPS` in `#22C55E`).
       - Bottom legend strip (`h=24`): `[■] >=30 FPS NOMINAL (#22C55E)` · `[■] 5–30 FPS CAUTION (#EAB308)` · `[■] <5 FPS CRITICAL (#EF4444)`.
  - **Right Telemetry & Controls Rail (`w=360`, `x=1080..1440, y=40..900`, `#111113`, left `1px #242428`):**
    - **2×2 Hairline KPI Grid (`h=152`, flush `1px` grid — no floating cards):**
      - `FIRE DETECTIONS`: `1` (`#FF3B30`)
      - `SMOKE DETECTIONS`: `1` (`#A855F7`)
      - `INFERENCE LATENCY`: `18.4 ms` (`#F4F4F5`)
      - `ACTIVE BACKEND`: `DirectML` (`#76B900`)
    - **Inference Parameters (`h=292`, `1px` bottom divider):**
      - Confidence Threshold slider (`0.35`, sharp `4×14` square thumb, `2px` track).
      - NMS IoU Threshold slider (`0.45`).
      - Input Tensor Size 3-segment bar (`320×320 | 480×480 | 640×640`).
      - Class Filter 2×2 sharp toggles with **consistent counts**: `[■] FIRE (1)`, `[■] SMOKE (1)`, `[ ] LIGHT (0)`, `[ ] NON-FIRE (0)`.
    - **Recent Event Stream (`y=484..900`):** Dense monospace table (`TIME | CLS | CONF | CAM`), `28px` rows, sharp `0px` class tag (`FIRE` / `SMOKE`), `EXPORT CSV` button in header.

### Screen 03: `03_Camera_Resolution_Matrix` (Camera & Resolution Capability Matrix)
- **Shell:** `220px` Left Sidebar (`Cameras & Res` active) + `40px` Top Utility Strip (`CAMERAS & RESOLUTION CAPABILITY MATRIX` | right `RE-PROBE HARDWARE`).
- **Top Device Probe Strip (`x=220, y=40, w=1220, h=64`, `#111113`, bottom `1px #242428`):**
  - Camera dropdown: `CAM-01 · Logitech C920 HD Pro (DirectShow)` (`w=380, h=32`).
  - Live probe status summary (Mono): `DEVICE PROBED · 10 MODES TESTED · 8 SUPPORTED · 2 UNSUPPORTED (HARDWARE LIMIT)`.
- **Main Split (`y=104..900`, `h=796`):**
  - **Left Resolution Capability Matrix (`w=840`, `x=220..1060`):**
    - Table header (`h=32`, `#17171A`, `T6` uppercase): `STATE | RESOLUTION | TIER | ASPECT | PIXEL FMT | MAX CAM | EST. YOLO | SELECT`.
    - **10 explicit resolution rows (`h=56` or `h=48` each, 4K down to 320×240):**
      1. `3840 × 2160` | `4K UHD` | `16:9` | `—` | `—` | `—` | `[UNSUPPORTED]` *(Disabled row: `#0C0C0E` fill, `#52525B` text, `lock-unsupported` icon, non-interactive)*
      2. `2560 × 1440` | `QHD` | `16:9` | `—` | `—` | `—` | `[UNSUPPORTED]` *(Disabled row)*
      3. `1920 × 1080` | `FHD` | `16:9` | `MJPG` | `30 FPS` | `36.4 FPS` | `SELECT`
      4. `1600 × 900` | `HD+` | `16:9` | `MJPG` | `30 FPS` | `41.0 FPS` | `SELECT`
      5. `1280 × 720` | `HD` | `16:9` | `MJPG` | `60 FPS` | `48.2 FPS` | `ACTIVE` *(Highlighted `#17171A` + `2px` `#76B900` left rail)*
      6. `960 × 540` | `qHD` | `16:9` | `MJPG` | `60 FPS` | `51.0 FPS` | `SELECT`
      7. `800 × 600` | `SVGA` | `4:3` | `YUY2` | `30 FPS` | `52.4 FPS` | `SELECT`
      8. `640 × 480` | `VGA` | `4:3` | `YUY2` | `60 FPS` | `54.8 FPS` | `SELECT`
      9. `480 × 360` | `nHD` | `4:3` | `YUY2` | `60 FPS` | `56.0 FPS` | `SELECT`
      10. `320 × 240` | `QVGA` | `4:3` | `YUY2` | `60 FPS` | `58.2 FPS` | `SELECT`
    - Footer Legend (`h=40`): Explains probe behavior (`Unsupported modes are automatically locked by live DirectShow/MediaFoundation capability negotiation`).
  - **Right Mode Diagnostics, Clean `NO FIRE` Preview & 3-Zone FPS Chart (`w=380`, `x=1060..1440`, `#111113`, left `1px #242428`):**
    - Clean `NO FIRE` camera preview card (`STATUS: NO FIRE` `#22C55E` sharp bar beneath clean frame — zero HUD overlays on video).
    - Compact 3-zone FPS transition sparkline demonstrating all 3 threshold colors (`<5` Red `#EF4444` → `5–30` Yellow `#EAB308` → `>=30` Green `#22C55E`).
    - Key-value monospace probe telemetry (`Capture API: DirectShow`, `Pixel Format: MJPG`, `USB Bandwidth: 14.8 MB/s`, `Letterbox Scale: 0.50x`).
    - Primary sharp CTA: `APPLY 1280×720 TO LIVE MONITOR`.

### Screen 04: `04_Settings_Hardware_Active` (Active Settings & Hardware Configuration)
- **Shell:** `220px` Left Sidebar (`Settings` active) + `40px` Top Utility Strip (`SETTINGS & HARDWARE CONFIGURATION` | right `RE-RUN SETUP WIZARD` + `APPLY & RELOAD`).
- **2-Column Swiss Configuration Grid (`x=220..1440, y=40..900`, `610px` | `610px`, divided by `1px #242428`):**
  - **Left Column (`610px`) — Compute, GPU & Discharge:**
    1. **Hardware Detection & Dedicated GPU (`h=196`):** Compact key-value readout (`CPU`, `GPU`, `VRAM`, `Driver`) + live editable `Dedicated GPU Mode` binary toggle (`YES — USE dGPU` | `NO — iGPU / CPU ONLY`).
    2. **Inference Backend Matrix (`h=316`):** 4 compact `56px` sharp selectable rows (ZERO marketing paragraphs!):
       - `ONNX Runtime — DirectML` | `ACTIVE` (`#76B900`) | `Universal DX12 GPU · best.onnx`
       - `NVIDIA TensorRT / CUDA` | `READY` (`#A1A1AA`) | `FP16 Engine Cache · Ultra-Low Latency`
       - `OpenVINO IR Runtime` | `READY` (`#A1A1AA`) | `Intel CPU/iGPU · best.xml (IR v11)`
       - `ONNX Runtime — CPU` | `FALLBACK` (`#82828C`) | `Multi-Thread x64 · 100% Portable`
    3. **Power & Discharge Profile (`h=216`):** Editable 3-option sharp selector (`AC PERFORMANCE` | `BALANCED` | `BATTERY / LOW DISCHARGE`) + live FPS Cap stepper (`UNLIMITED / 30 / 15 FPS`) and CPU thread limit (`8 THREADS`).
  - **Right Column (`610px`) — Model, Theme & Persistence:**
    1. **Model File Paths (`h=228`):** Sharp input fields + `BROWSE` buttons for `ONNX Model (Models\best.onnx)` and `OpenVINO IR (Models\best_openvino_model\best.xml)`, plus `FP16 Engine Caching` sharp toggle switch.
    2. **Hardware Platform Accent Theme (`h=196`):** 4 sharp swatch tiles (`AUTO-DETECT`, `NVIDIA #76B900`, `AMD #ED1C24`, `INTEL #0071C5`) with `0px` color squares and live preview strip.
    3. **Alerts & Capture Storage (`h=192`):** Auto-snapshot on fire toggle, Snapshot directory path, Alert audio chime toggle, CSV log retention limit.
    4. **Configuration Lifecycle (`h=160`):** `Config Path: %AppData%\FireGuardAI\config.json` + explicit `RE-RUN FIRST-RUN WIZARD` button + `RESET FACTORY DEFAULTS` + primary `APPLY & RELOAD ENGINE`.

### Screen 05: `05_Design_System_Spec` (Design System, Typography & Icon Spec Sheet)
- **Purpose:** Standalone `1440×900` engineering reference board inside the FigCraft file verifying all v2 tokens, type scale, icons, strict `0px`-radius components, and a concise v1 Slop vs v2 Engineered comparison strip.
- **4-Quadrant Swiss Grid (`x=0..1440, y=0..900`):**
  - **Top Header (`h=56`):** `FIREGUARD AI V2 — DESIGN SYSTEM SPECIFICATION BOARD` + `CORNER RADIUS: 0PX STRICT · OBSIDIAN NEUTRALS · SWISS GRID`.
  - **Quadrant 1 (`x=0..720, y=56..478`) — Color Architecture:** Neutral obsidian swatches (`#050506` → `#1E1E22`), Hairlines (`#242428` / `#34343B`), 3 Hardware Platform swatches (`#76B900` / `#ED1C24` / `#0071C5`), Semantic Fire/Smoke (`#FF3B30` / `#A855F7`), and FPS Threshold Band swatches (`#EF4444 <5` / `#EAB308 5-30` / `#22C55E >=30`) with exact hex labels.
  - **Quadrant 2 (`x=720..1440, y=56..478`) — 6-Step Typography Scale:** Live rendered specimen rows for `T1 (28px Mono)` through `T6 (10px Uppercase Sans)` plus a tabular-nums column alignment proof (`48.20` vs `11.11` vs `04.88`).
  - **Quadrant 3 (`x=0..720, y=478..900`) — 12-Icon Geometric Vector Matrix:** All 12 sharp square-cap icons rendered at `24×24` on visible `4px` blueprint sub-grids with icon names and stroke rules (`1.75px/2px · square cap · miter join`).
  - **Quadrant 4 (`x=720..1440, y=478..900`) — Strict 0px Component Kit & v1 vs v2 Comparison:** Primary/Secondary/Danger buttons, sharp text input, active/inactive sidebar row, disabled `[UNSUPPORTED]` resolution row, clean `0px` Fire/Smoke bounding-box sample, FPS threshold legend bar, and a compact `v1 AI SLOP (Banned)` vs `v2 ENGINEERED (Enforced)` audit matrix.
