# Settings contract (add-on <-> configurator)

All settings live in the game's `ReShade.ini` (next to `starwarssquadrons.exe`).
Luma uses the section **`[Luma]`** for its core settings. The configurator must read and write the same keys.

## Core keys (Luma Framework)
| Key | Type | Values |
|---|---|---|
| `SRUserType` | int | 0 = None (native TAA), 1 = Auto, 2 = DLSS, 3 = FSR 3, 4 = FSR 4, 5 = XeSS |
| `DLSSRenderPreset` | int | 0 = Default, 5 = E, 6 = F, 10 = J, 11 = K, 12 = L, 13 = M |

## Mod keys (Star Wars Squadrons module)
| Key | Type | Values | Status |
|---|---|---|---|
| `SWS_Sharpness` | float | 0.0 - 1.0, default 0.5 (RCAS after DLSS, 0 = off) | implemented |
| `SWS_LodBias` | float | -2.0 - 0.0, default -1.0 (texture mip LOD bias while DLSS runs, added to log2(render/output)) | implemented |
| `SWS_AutoExposure` | int | 0 / 1, default 1 | implemented |
| `SWS_MVFlipX` / `SWS_MVFlipY` | int | 0 / 1, defaults 1 / 1 (calibration, advanced) | implemented |
| `SWS_JitterFlipX` / `SWS_JitterFlipY` | int | 0 / 1, defaults 0 / 1 (calibration, advanced) | implemented |
| `SWS_MVJittered` | int | 0 / 1, default 0 (calibration, advanced) | implemented |
| `SWS_QualityMode` | int | 0 = DLAA, 1 = Quality, 2 = Balanced, 3 = Performance, 4 = Ultra Performance, 5 = Custom | planned (upscaling) |
| `SWS_CustomRenderScale` | float | 0.33 - 1.0 | planned (upscaling) |
| `SWS_DebugOverlay` | int | 0 / 1 | planned |

## Game profile (`Documents\STAR WARS Squadrons\settings\ProfileOptions_profile`)
Plain text `Key Value` lines, **ANSI (Windows-1252) encoded, not UTF-8** (e.g. audio device names with accents).
Edit it byte-preserving (read/write with Latin-1 / code page 28591, or replace bytes), only while the game is closed
(the game rewrites it on exit), and keep a backup. Values the mod needs:
- `GstRender.EnableDx12 0` (the mod is DX11 only)
- `GstRender.EnableDynamicResolution 0` (not exposed in the PC options menu; dynamic resolution makes the TAA run below the output size)
