# Settings contract (add-on <-> configurator)

All mod settings live in the game's `ReShade.ini` (next to `starwarssquadrons.exe`), section **`[Luma]`**.
The configurator must read and write exactly these keys, and must not touch other keys or sections.

## Quality modes
The mod's **supersampling factor** sets the DLSS output size (display resolution x factor, downsampled back to the
display afterwards). The **quality mode** is the DLSS ratio applied to that output, as in any DLSS game. The game renders at
`output x ratio`, so the game's render scale (`GstRender.ResolutionScale` in the game profile, which may exceed 1.0) is
**supersampling x DLSS ratio**. Example at 1080p, Quality + 1.5x: DLSS output 2880x1620, game render scale
1.5 x 0.667 = 1.0 (1920x1080).

| Mode (`SWS_QualityMode`) | DLSS ratio | Notes |
|---|---|---|
| 0 = DLAA | 1.000 | |
| 1 = Quality | 0.667 | |
| 2 = Balanced | 0.580 | |
| 3 = Performance | 0.500 | |
| 4 = Ultra Performance | 0.333 | the game may clamp very low scales |
| 5 = Custom | `SWS_CustomRenderScale` | |
| 6 = Off (native TAA) | 1.000 | this target keeps the game's TAA at 100% render scale; `SRUserType = 0` only when flat screen and VR are both Off |

VR (`SWS_VRQualityMode`) has the same modes, with `SWS_VRCustomRenderScale` for Custom. In VR the DLSS output is the
headset's recommended eye size x `SWS_VRResolutionFactor` (per axis), so the game's VR render scale is
**resolution factor x VR DLSS ratio** (Off: the factor alone, the game's TAA at that resolution). The add-on lowers the
factor if needed so that the side-by-side texture (2 eyes wide) stays within D3D11's 16384 pixel limit.

The ratios are at least 0.333, so DLSS never upscales more than 3x per axis. The render scale is applied at game start
(profile) or from the game's own video menu; the add-on takes the render size it actually gets and outputs at
display x `SWS_SuperSampling`, so changing only the supersampling factor live (in-game panel) changes the effective
DLSS ratio, not the render cost. Not verified yet: the highest `ResolutionScale` the game accepts.

## Core keys (Luma Framework)
| Key | Type | Values |
|---|---|---|
| `SRUserType` | int | 0 = None (native TAA), 1 = Auto, 2 = DLSS, 3 = FSR 3, 4 = FSR 4, 5 = XeSS |
| `DLSSRenderPreset` | int | 0 = Default, 5 = E, 6 = F, 10 = J, 11 = K, 12 = L, 13 = M |

## Mod keys (Star Wars Squadrons module)
| Key | Type | Values | Status |
|---|---|---|---|
| `SWS_QualityMode` | int | see above, default 0 | the add-on only reads 6 = Off (flat screen keeps the native TAA); otherwise configurator only (the add-on reads the real render size) |
| `SWS_CustomRenderScale` | float | 0.33 - 1.0, default 1.0 (DLSS ratio of the Custom mode) | configurator only |
| `SWS_SuperSampling` | float | 1.0 - 3.0 in 0.1 steps, default 1.0 | add-on (live) + configurator |
| `SWS_VRQualityMode` | int | same values as `SWS_QualityMode`, default 0 | the add-on only reads 6 = Off (VR eyes keep the native TAA); otherwise configurator only (in VR the add-on targets the headset's recommended eye size and upscales from whatever the game renders) |
| `SWS_VRCustomRenderScale` | float | 0.33 - 1.0, default 1.0 (VR render scale of the VR Custom mode) | configurator only |
| `SWS_VRResolutionFactor` | float | 1.0 - 3.0 in 0.1 steps, default 1.0 (per axis: DLSS's VR output = recommended eye size x factor) | add-on (read at start) + configurator |
| `SWS_Sharpness` | float | 0.0 - 2.0, default 1.0 (RCAS after DLSS, 0 = off) | implemented |
| `SWS_LodBias` | float | -2.0 - 0.0, default -1.0 (texture mip LOD bias while DLSS runs, added to log2(render/output)) | implemented |
| `SWS_AutoExposure` | int | 0 / 1, default 1 | implemented |
| `SWS_VRSkipMirror` | int | 0 / 1, default 0: in VR the game's desktop window (a mirror of the headset, paced to the monitor) isn't presented | add-on (live: panel and Ctrl+Shift+M, saved) + configurator |
| `SWS_MVFlipX` / `SWS_MVFlipY` | int | 0 / 1, defaults 1 / 1 (calibration, advanced) | implemented |
| `SWS_JitterFlipX` / `SWS_JitterFlipY` | int | 0 / 1, defaults 0 / 1 (calibration, advanced) | implemented |
| `SWS_MVJittered` | int | 0 / 1, default 0 (calibration, advanced) | implemented |

## Game profile (`Documents\STAR WARS Squadrons\settings\ProfileOptions_profile`)
Plain text `Key Value` lines, **ANSI (Windows-1252) encoded, not UTF-8** (e.g. audio device names with accents).
Edit it byte-preserving (read/write with Latin-1 / code page 28591), only while the game is closed
(the game rewrites it on exit), and keep a backup. Values the mod writes:
- `GstRender.EnableDx12 0` (the mod is DX11 only)
- `GstRender.EnableDynamicResolution 0` (not exposed in the PC options menu; dynamic resolution makes the TAA run below the output size)
- `GstRender.ResolutionScale <supersampling x DLSS ratio>` (6 decimals, e.g. `0.667000`; above 1.0 with supersampling)
- `GstRender.ResolutionScaleVR <VR resolution factor x VR DLSS ratio>` (the game's VR render scale, relative to the runtime's recommended eye size; above 1.0 with the factor)
- A target that is Off gets 100% (`1.000000`), times the resolution factor in VR. Not verified yet: the highest `ResolutionScaleVR` the game accepts.

Display card (written to the profile and to the keys `BootOptions`, in the same folder, already has):
- `GstRender.FullscreenScreen <n>`: the monitor, as the DXGI output index of the first GPU (assumed to be the game's numbering; to verify in game)
- `GstRender.FullscreenEnabled` / `GstRender.FullscreenMode`: `1` / `0` = exclusive fullscreen, `0` / `2` = borderless window (other combinations are left untouched)
- `GstRender.ResolutionWidth` / `ResolutionHeight` / `FullscreenRefreshRate`: a DXGI mode of that monitor (refresh rate as the exact rational, e.g. `75.028999`); borderless writes the monitor's desktop mode.
  A fullscreen mode the monitor lacks (seen: 1024x768 @ 75 Hz, a mode of another monitor, on a 75 Hz monitor that only has 1024x768 @ 60) keeps the game from starting.
