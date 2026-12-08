# Star Wars Squadrons DLSS Mod

Adds NVIDIA DLSS (DLAA and Super Resolution) to **STAR WARS: Squadrons** by replacing the game's TAA, with live settings in an in-game menu and an easy Windows configurator.

Created by **Harlock**.

> Status: in development.

## Requirements
- NVIDIA RTX GPU
- STAR WARS: Squadrons (PC, DirectX 11 mode)
- Easy Anti-Cheat disabled (the mod is injected via ReShade, so it cannot work with EAC active; online multiplayer is not supported)

## VR
The mod also works in the game's PC VR mode (OpenVR: SteamVR, Virtual Desktop and other SteamVR headsets), with DLSS on each eye:
- **VR mode** in the configurator (Settings tab, DLSS settings) sets the game's VR resolution scale. DLAA renders each eye at the headset's recommended resolution; Quality, Balanced, Performance, Ultra Performance and Custom render below it and DLSS upscales each eye back to that resolution, which is what the headset receives. Off keeps the game's own anti-aliasing in VR. Supersampling applies to the flat screen only.
- **Select DLSS before entering VR** (the configurator does it when the flat-screen or VR mode isn't Off). Switching DLSS on later in a VR session only gives DLAA at the game's render resolution until the game is restarted.
- **Set your monitor's refresh rate at or above the headset's.** The game still presents its desktop window once per frame, and that window paces VR: with a 60 Hz monitor, VR is capped at 60 fps.
- **Preset K** is the best fit for VR. Preset M costs about three times more at VR resolutions.
- The in-game panel (Home key) works in the desktop window; in the headset it depends on ReShade's VR support.

## Repository layout
| Path | Content |
|---|---|
| `Luma-Framework/` | Fork of [Luma Framework](https://github.com/Filoppi/Luma-Framework) (submodule). The mod lives in `Source/Games/Star Wars Squadrons/`. |
| `Configurator/` | Windows app: install, uninstall, settings, updates. |
| `docs/` | Technical notes (settings contract, reverse-engineering notes). |

## Credits
See [CREDITS.md](CREDITS.md).
