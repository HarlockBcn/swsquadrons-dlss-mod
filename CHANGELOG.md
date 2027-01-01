# Changelog

## [Unreleased]

## [0.2.2] - 2027-01-01

### Configurator
- Uninstall removes everything the mod added to the game folder, so nothing is left for Easy Anti-Cheat to object to: `dxgi.dll`, `nvngx_dlss.dll`, the add-on, the whole `Luma` folder (with the shaders compiled while playing), the logs and ReShade's configuration. Before, it could put the mod's own `dxgi.dll` and `nvngx_dlss.dll` back (when installed over an earlier copy of the mod, it took them for original files), and it removed only the add-on if the install manifest was missing.
- A `dxgi.dll` or `nvngx_dlss.dll` that isn't the mod's (e.g. your own ReShade) is no longer put back in the game: it's kept in `SWSquadronsDLSS_Backup` as `<name>.original`. Your ReShade configuration and presets are kept.
- Uninstall lists what it will delete before doing it, and also works on the files left by earlier versions' uninstaller.

## [0.2.1] - 2026-12-09

### Mod
- VR with DLSS upscaling: the ship presentations (the "cinema" scenes projected in front of you) showed only the ships' lights and engines, without their models. The mod enlarged, when the game created it, every texture shaped like the side-by-side image the game submits to the headset; the presentations' own render targets matched too, and the game's depth buffer no longer fit them. The game's textures are now left alone: the eyes are composed at the headset's resolution into a texture of the mod's, handed to the VR runtime at submit time (OpenVR `IVRCompositor::Submit`).
- VR: the presentations are projected at the headset's resolution (they have no DLSS, but their image is wider than an eye at the reduced render scale), so they are sharper with the DLSS upscaling modes.
- VR: DLSS no longer has to be selected before entering VR.

## [0.2.0] - 2026-12-08

### Configurator
- Display card (Settings tab): monitor selector when there is more than one, window mode (fullscreen / borderless window) and fullscreen resolution, listing only the modes the chosen monitor supports. Writes the game profile and BootOptions.
- Warns when the game is set to a fullscreen mode its monitor doesn't have (e.g. one from another monitor), which can keep the game from starting.
- One "DLSS settings" card (Display first) with a Flat screen / VR switch: each shows only its own options (mode, render scale, supersampling for flat screen; VR mode and the mirror option for VR), followed by the options for both (preset, sharpness, LOD bias, auto exposure).
- VR gets the same modes as flat screen: Custom (its own render scale) and Off. Off now applies to its own target only: flat screen or VR can keep the game's TAA while the other uses DLSS.
- Off sets that target's render scale back to 100% (before, the game kept the scale of the previous mode, e.g. VR at 67% after Quality).
- VR section note: keep the game's window (the mirror) in focus, or the game may not work properly.
- VR: "Skip the desktop mirror" option (off by default), with a note on what it does: skipped, VR runs at the headset's refresh rate; not skipped, VR is limited to the monitor's refresh rate.
- The render scale slider only shows in Custom mode.
- VR: resolution factor slider (1.0x-3.0x per axis); the game's VR render scale becomes factor x the mode's ratio (Off: the factor).
- VR section: the explanations under the resolution factor and the mirror option are collapsible. New "VR performance tips": turn off motion blur, HDR and VSync in VR, and lower above all Shadow and Volumetric quality. Skipping the mirror is now described as the fix for a VR frame rate capped at the monitor's refresh rate, after turning VSync off.
- Application icon (window, taskbar and exe).

### Mod
- VR resolution factor (`SWS_VRResolutionFactor`, 1.0x-3.0x per axis, configurator): DLSS's VR output is the headset's recommended eye resolution x the factor, for runtimes that can't raise their own (Virtual Desktop through SteamVR). The in-game panel shows the resulting per-eye resolution.
- Flat screen or VR can be left on the game's TAA on their own (`SWS_QualityMode` / `SWS_VRQualityMode` = 6).
- The in-game panel labels supersampling as flat screen only.
- VR: "skip mirror" option (`SWS_VRSkipMirror`, off by default): the game's desktop window (a mirror of the headset) isn't presented while in VR, so the monitor's refresh rate no longer caps VR (60 -> 90 fps measured with a 60 Hz monitor and a 90 Hz headset). The window keeps its last image; Ctrl+Shift+M (or the panel) toggles it in game.
- The in-game panel shows the GPU time of the whole frame (first draw to present), with or without DLSS, to compare settings in the same scene.

## [0.1.0] - 2026-12-08
First release.

### Mod (DX11)
- DLSS DLAA replacing the game's TAA, with live settings in the ReShade overlay (Luma tab).
- DLSS upscaling driven by the game's Resolution Scale (67% Quality, 58% Balanced, 50% Performance, 33% Ultra Performance), SDR and scRGB (fp16) output.
- Supersampling (1.0x-3.0x): DLSS outputs at display x factor and the final pass downsamples to the display (Catmull-Rom); live slider in the in-game panel.
- DLSS preset selection, RCAS sharpness (0-2), texture LOD bias, DLSS auto exposure.
- Works fullscreen and windowed.
- VR (OpenVR: SteamVR, Virtual Desktop): DLSS per eye. VR is recognized from the game's own rendering (two eye views per frame), independently of ReShade's VR hook.
- VR DLAA at 100% VR resolution scale, and DLSS upscaling per eye below it: each eye is upscaled to the headset's recommended eye resolution, with the game's tonemap and UI re-run at that size.
- Status in the panel (sizes, DLSS GPU time per frame, per eye in VR), diagnostics and calibration options.

### Configurator (Windows)
- Install/uninstall with backups, game detection, status checks and a launch button.
- All DLSS settings: the quality card switches between Flat screen and VR (writes the game's Resolution Scale = supersampling x quality ratio, and `GstRender.ResolutionScaleVR` for VR); the Image settings apply to both.
- Easy Anti-Cheat: status line, and an explicit Yes/No confirmation (No by default) before installing the mod or launching the game with it while EAC is enabled (the mod can't work with EAC, and modified files with EAC running may get the account banned).
- About: "How to play without Easy Anti-Cheat" steps (single player only) and VR notes.
- Says when the ModFiles folder is missing next to the configurator.
- Marks ReShade's tutorial as done, so its startup banner doesn't stay on screen.
- Update checker/installer from GitHub Releases.
