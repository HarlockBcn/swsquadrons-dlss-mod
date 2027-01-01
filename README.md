# Star Wars Squadrons DLSS Mod

Adds NVIDIA DLSS (DLAA and Super Resolution) to **STAR WARS: Squadrons** by replacing the game's TAA, with live settings in an in-game menu and an easy Windows configurator.

Created by **Harlock**.

> Status: in development.

## Requirements
- NVIDIA RTX GPU
- STAR WARS: Squadrons (PC, DirectX 11 mode)
- Easy Anti-Cheat disabled (the mod is injected via ReShade, so it cannot work with EAC active; online multiplayer is not supported)

## Uninstalling (and playing online again)
Close the game and press **Uninstall** in the configurator. It lists and removes everything the mod added to the game folder: `dxgi.dll` (ReShade), `nvngx_dlss.dll`, the add-on, the `Luma` folder, the logs and ReShade's configuration. If you already had your own ReShade, its configuration is kept and its `dxgi.dll` stays in `SWSquadronsDLSS_Backup` as `dxgi.dll.original`, out of the anti-cheat's way.

If you uninstalled with v0.2.1 or older, `dxgi.dll` may still be in the game folder: open a newer configurator and press Uninstall again.

The mod doesn't change Easy Anti-Cheat's files. If you disabled it yourself, undo that (or repair the game in the EA app / Steam) before playing online.

## VR
The mod also works in the game's PC VR mode (OpenVR: SteamVR, Virtual Desktop and other SteamVR headsets), with DLSS on each eye:
- **VR mode** in the configurator (Settings tab, DLSS settings) sets the game's VR resolution scale. DLAA renders each eye at the headset's recommended resolution; Quality, Balanced, Performance, Ultra Performance and Custom render below it and DLSS upscales each eye back to that resolution, which is what the headset receives. Off keeps the game's own anti-aliasing in VR. Supersampling applies to the flat screen only.
- **Resolution factor** (configurator VR section, 1.0x-3.0x per axis): multiplies the headset's recommended eye resolution, for runtimes that can't raise it themselves (Virtual Desktop through SteamVR). DLSS outputs at that resolution and the game's VR render scale is set to factor x the mode's ratio (with Off, the game renders at the factor itself). Pixels grow with the square of the factor: 1.5x is 2.25x the pixels.
- **Performance tips for VR**: turn off motion blur, HDR and vertical sync (VSync) in the game's options, and lower above all Shadow quality and Volumetric quality in its VR graphics options.
- **Skip the desktop mirror** (configurator VR section, off by default; **Ctrl+Shift+M** toggles it in game), only if your VR frame rate is stuck at the monitor's refresh rate (for example 60 fps with a 60 Hz monitor). Turn VSync off first; if it's still capped, skip the mirror: the game presents its desktop window, a mirror of the headset, once per frame, and on some setups Windows paces that window to the monitor. Skipped, VR runs at the headset's refresh rate and the window keeps its last image. A monitor refresh rate at or above the headset's also avoids the cap.
- **Use a borderless window** for VR: with the game in exclusive fullscreen the headset showed only SteamVR's background.
- **Keep the game's window (the mirror) in focus** while playing in VR: if another window takes the focus, the game may not work properly (e.g. it stops responding to the controls). Click the game's window to give it the focus back.
- **Preset K** is the best fit for VR. Preset M costs about three times more at VR resolutions.
- The in-game panel (Home key) works in the desktop window (shown again with Ctrl+Shift+M while the mirror is skipped); in the headset it depends on ReShade's VR support.

## When DLSS makes a difference in this game (and when it doesn't)
Squadrons is a light game for a modern RTX card: a 2020 Frostbite forward renderer that often isn't limited by the GPU at native resolution. That changes what DLSS is good for here.

**What DLSS costs.** DLSS works at its output resolution, not at the render resolution, so its cost doesn't shrink with the quality mode: Quality costs about as much as DLAA. Rendering at 67% saves the part of the frame that depends on resolution, and in this game that part is small. Measured in VR (RTX 4080 SUPER, Virtual Desktop at 90 Hz, 2928x2936 per eye, preset K, GPU time of the whole frame):

| VR setting | GPU frame time | Frame rate |
|---|---|---|
| Off (game TAA, 100%) | 6.6 ms (menu), 7.0 ms (mission) | 90 (capped) |
| Quality (render 67%, DLSS 1.6 ms per eye) | 7.3 ms (menu), 8.0 ms (mission) | 90 (capped) |
| Quality, resolution factor 1.2 (DLSS 2.2 ms per eye) | 10.6 ms | ~79 |

Quality costs slightly *more* than native TAA at 100% on this card: DLSS adds about 3 ms per frame, and rendering at 67% saves about 2-2.5 ms. Both grow with resolution at about the same pace, so raising the resolution doesn't by itself turn DLSS into a frame-rate gain. Flat-screen frame times haven't been measured yet; the same reasoning applies, with a much smaller DLSS cost at monitor resolutions.

**Where you'll notice it: image quality.** DLSS replaces the game's TAA, which is soft and sharpens its output to compensate. At the same output resolution DLSS keeps more detail (about 20-30% more than TAA at 67% render scale, measured on screenshots). DLAA (100%) gives the cleanest image. On a fast card the most visible gain comes from spending the spare GPU time on resolution: supersampling on a flat screen, the resolution factor in VR.

**Where you won't: frame rate, when the game already reaches it.** If the game already hits your monitor's or headset's refresh rate at native resolution, a lower render scale can't raise it: the frame rate stays the same and only the GPU headroom changes, sometimes downwards. The same holds when the CPU is the limit, or in VR when the desktop mirror paces the game (see *Skip the desktop mirror* above). DLSS only gains frames where native rendering misses the target: a weaker GPU, 4K or above, or a high VR resolution factor.

**Choosing a setting**
- Judge it with the **GPU frame time** in the in-game panel (Home key), not with the frame rate: two settings can both show 90 fps with very different headroom. Compare them in the same scene; at 90 Hz a frame has 11.1 ms, at 60 Hz 16.7 ms.
- **Fast GPU, native already at the refresh rate:** pick for image quality. DLAA if it fits the frame time (in VR it adds about 3.5-4 ms per frame on top of native, an estimate from the per-eye cost), otherwise Quality, and use the remaining headroom on supersampling or the VR resolution factor.
- **GPU-limited (weaker card, 4K, high VR factor):** Quality or Balanced to recover frame rate, keeping the detail close to native.
- **Preset:** K looks best. E (CNN) costs about half as much in VR, at the price of a softer image. M costs about three times K at VR resolutions.

## Repository layout
| Path | Content |
|---|---|
| `Luma-Framework/` | Fork of [Luma Framework](https://github.com/Filoppi/Luma-Framework) (submodule). The mod lives in `Source/Games/Star Wars Squadrons/`. |
| `Configurator/` | Windows app: install, uninstall, settings, updates. |
| `docs/` | Technical notes (settings contract, reverse-engineering notes). |

## Credits
See [CREDITS.md](CREDITS.md).
