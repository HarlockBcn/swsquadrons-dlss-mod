# Star Wars Squadrons DLSS Mod

Adds NVIDIA DLSS (DLAA and Super Resolution) to **STAR WARS: Squadrons** by replacing the game's TAA, with live settings in an in-game menu and an easy Windows configurator.

Created by **Harlock**.

> Status: in development.

## Requirements
- NVIDIA RTX GPU
- STAR WARS: Squadrons (PC, DirectX 11 mode)
- Easy Anti-Cheat disabled (the mod is injected via ReShade, so it cannot work with EAC active; online multiplayer is not supported)

## Repository layout
| Path | Content |
|---|---|
| `Luma-Framework/` | Fork of [Luma Framework](https://github.com/Filoppi/Luma-Framework) (submodule). The mod lives in `Source/Games/Star Wars Squadrons/`. |
| `Configurator/` | Windows app: install, uninstall, settings, updates. |
| `docs/` | Technical notes (settings contract, reverse-engineering notes). |

## Credits
See [CREDITS.md](CREDITS.md).
