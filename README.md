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
- **Resolution factor** (configurator VR section, 1.0x-3.0x per axis): multiplies the headset's recommended eye resolution, for runtimes that can't raise it themselves (Virtual Desktop through SteamVR). DLSS outputs at that resolution and the game's VR render scale is set to factor x the mode's ratio (with Off, the game renders at the factor itself). Pixels grow with the square of the factor: 1.5x is 2.25x the pixels.
- **Select DLSS before entering VR** (the configurator does it when the flat-screen or VR mode isn't Off). Switching DLSS on later in a VR session only gives DLAA at the game's render resolution until the game is restarted.
- **Skip the desktop mirror** (configurator VR section, off by default; **Ctrl+Shift+M** toggles it in game). The game presents its desktop window, a mirror of the headset, once per frame, and Windows paces that window to the monitor: with a 60 Hz monitor VR would be capped at 60 fps. Skipped, VR runs at the headset's refresh rate and the window keeps its last image. With the mirror shown, set your monitor's refresh rate at or above the headset's.
- **Use a borderless window** for VR: with the game in exclusive fullscreen the headset showed only SteamVR's background.
- **Keep the game's window (the mirror) in focus** while playing in VR: if another window takes the focus, the game may not work properly (e.g. it stops responding to the controls). Click the game's window to give it the focus back.
- **Preset K** is the best fit for VR. Preset M costs about three times more at VR resolutions.
- The in-game panel (Home key) works in the desktop window (shown again with Ctrl+Shift+M while the mirror is skipped); in the headset it depends on ReShade's VR support.

## Repository layout
| Path | Content |
|---|---|
| `Luma-Framework/` | Fork of [Luma Framework](https://github.com/Filoppi/Luma-Framework) (submodule). The mod lives in `Source/Games/Star Wars Squadrons/`. |
| `Configurator/` | Windows app: install, uninstall, settings, updates. |
| `docs/` | Technical notes (settings contract, reverse-engineering notes). |

## Credits
See [CREDITS.md](CREDITS.md).
