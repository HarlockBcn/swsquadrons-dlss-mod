# Changelog

## [Unreleased]

## [0.2.0] - 2026-12-08
### Added
- VR (OpenVR: SteamVR, Virtual Desktop): DLSS per eye. VR is recognized from the game's own rendering (two eye views per frame), independently of ReShade's VR hook.
- VR DLAA at 100% VR resolution scale, and DLSS upscaling per eye below it: each eye is upscaled to the headset's recommended eye resolution, with the game's tonemap and UI re-run at that size, and the texture the game submits to the headset created at that size.
- Configurator: VR quality mode (writes the game's VR resolution scale, `GstRender.ResolutionScaleVR`) with VR notes.
- Configurator: the DLSS quality card switches between Flat screen and VR (VR by default); the Image settings apply to both.
- Configurator: "How to play without Easy Anti-Cheat" steps in About (single player only).
- DLSS GPU time per frame (per eye in VR) in the panel's status.
- Development builds: VR and frame pacing diagnostics (`SWS_VRDiag.txt`), frame log hotkey (Ctrl+Shift+L).

### Fixed
- Luma no longer treats ReShade's OpenVR swapchain as a DXGI swapchain.

### Changed
- Upscaling takes a single post-TAA snapshot per view instead of one copy per post-TAA draw.
- README: VR notes (select DLSS before VR, monitor refresh rate, preset).
- Configurator: the mod status says when the ModFiles folder is missing next to the configurator, instead of pointing to a disabled button.

## [0.1.1] - 2026-12-08
### Changed
- The configurator warns before installing the mod or launching the game with it while Easy Anti-Cheat is enabled (the mod can't work with EAC, and modified files with EAC running may get the account banned): explicit Yes/No confirmation, No by default.
- Clearer Easy Anti-Cheat status line and About text (online ban risk).

## [0.1.0] - 2026-12-08
### Added
- DLSS DLAA replacing the game's TAA (DX11), with live settings in the ReShade overlay (Luma tab).
- DLSS preset selection (Luma core), RCAS sharpness (0-2), texture LOD bias, DLSS auto exposure.
- Status, diagnostics (sizes, constants, jitter phases) and calibration options.
- Works fullscreen and windowed (padded / mismatched render targets).
- DLSS upscaling driven by the game's Resolution Scale (67% Quality, 58% Balanced, 50% Performance, 33% Ultra Performance), SDR and scRGB (fp16) output.
- Frame logger and upscaling debug views for development.
- Supersampling (1.0x-3.0x): DLSS outputs at display x factor and the final pass downsamples to the display (Catmull-Rom); live slider in the in-game panel.
- Windows configurator: install/uninstall with backups, game detection, status checks, all DLSS settings (writes the game's Resolution Scale = supersampling x quality ratio), launch button, update checker/installer from GitHub Releases.

### Fixed
- Upscaling/supersampling in windowed mode (the game's final pass is a pixel shader there).
- The game quitting at boot in fullscreen (the swapchain is now left exactly as the game creates it).
- ReShade's startup banner staying on screen (the configurator marks its tutorial as done).
