# Settings contract (add-on <-> configurator)

All mod settings live in the game's `ReShade.ini` (next to `starwarssquadrons.exe`), section **`[Luma]`**.
The configurator must read and write exactly these keys, and must not touch other keys or sections.

## Quality modes
A quality mode = the game's **render scale** (internal resolution, `GstRender.ResolutionScale` in the game profile) +
the mod's **supersampling factor** (DLSS output = display resolution x factor, downsampled back to the display).

| Mode (`SWS_QualityMode`) | Game render scale | Notes |
|---|---|---|
| 0 = DLAA | 1.000 | |
| 1 = Quality | 0.667 | |
| 2 = Balanced | 0.580 | |
| 3 = Performance | 0.500 | |
| 4 = Ultra Performance | 0.333 | the game may clamp very low scales |
| 5 = Custom | `SWS_CustomRenderScale` | |
| 6 = Off (native TAA) | unchanged | `SRUserType = 0` |

Constraint: DLSS upscales at most 3x per axis, so `SWS_SuperSampling / render scale <= 3.0`.
The render scale is applied at game start (profile) or live from the game's own video menu; the add-on detects the mode
from the actual render size, so the menu value always wins. The supersampling factor applies live.

## Core keys (Luma Framework)
| Key | Type | Values |
|---|---|---|
| `SRUserType` | int | 0 = None (native TAA), 1 = Auto, 2 = DLSS, 3 = FSR 3, 4 = FSR 4, 5 = XeSS |
| `DLSSRenderPreset` | int | 0 = Default, 5 = E, 6 = F, 10 = J, 11 = K, 12 = L, 13 = M |

## Mod keys (Star Wars Squadrons module)
| Key | Type | Values | Status |
|---|---|---|---|
| `SWS_QualityMode` | int | see above, default 0 | configurator only (the add-on reads the real render size) |
| `SWS_CustomRenderScale` | float | 0.33 - 1.0, default 1.0 | configurator only |
| `SWS_SuperSampling` | float | 1.0 - 3.0 in 0.1 steps, default 1.0 | add-on (live) + configurator |
| `SWS_Sharpness` | float | 0.0 - 2.0, default 1.0 (RCAS after DLSS, 0 = off) | implemented |
| `SWS_LodBias` | float | -2.0 - 0.0, default -1.0 (texture mip LOD bias while DLSS runs, added to log2(render/output)) | implemented |
| `SWS_AutoExposure` | int | 0 / 1, default 1 | implemented |
| `SWS_MVFlipX` / `SWS_MVFlipY` | int | 0 / 1, defaults 1 / 1 (calibration, advanced) | implemented |
| `SWS_JitterFlipX` / `SWS_JitterFlipY` | int | 0 / 1, defaults 0 / 1 (calibration, advanced) | implemented |
| `SWS_MVJittered` | int | 0 / 1, default 0 (calibration, advanced) | implemented |

## Game profile (`Documents\STAR WARS Squadrons\settings\ProfileOptions_profile`)
Plain text `Key Value` lines, **ANSI (Windows-1252) encoded, not UTF-8** (e.g. audio device names with accents).
Edit it byte-preserving (read/write with Latin-1 / code page 28591), only while the game is closed
(the game rewrites it on exit), and keep a backup. Values the mod writes:
- `GstRender.EnableDx12 0` (the mod is DX11 only)
- `GstRender.EnableDynamicResolution 0` (not exposed in the PC options menu; dynamic resolution makes the TAA run below the output size)
- `GstRender.ResolutionScale <scale>` for the selected quality mode (6 decimals, e.g. `0.667000`)
