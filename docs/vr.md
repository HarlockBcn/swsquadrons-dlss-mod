# VR support (work in progress)

The game's PC VR mode goes through OpenVR (`openvr_api.dll` ships with the game and is loaded even in flat mode).
OpenXR runtimes are reachable through OpenComposite without any work on our side; the DLSS hook is in the game's D3D11
TAA, upstream of the runtime.

## Known so far
- The game's TAA settings also apply in VR, and it renders one view per eye (forward renderer).
- ReShade (OpenVR hook) wraps `IVRCompositor::Submit` in a second `reshade::api::swapchain` (`get_hwnd() == nullptr`,
  native object = `vr::IVRCompositor*`, back buffer = a side-by-side copy of both eyes). It fires `init_swapchain` on the
  first submit and `present` once per eye submit (left then right; the effect runtime presents after the right eye).
  Luma's Core assumed every swapchain is DXGI (`IDXGISwapChain::GetDesc`): the VR one must be ignored there.
- Phase 1 (diagnostics) collects the rest: TAA resolves per frame and their sizes, eye texture layout, the pass that
  writes the submitted eye textures, and whether the desktop mirror still presents every frame.

## Phase 1 diagnostics build
- While ReShade's VR swapchain exists, every TAA resolve is left to the game (no DLSS) and recorded.
- `SWS_VRDiag.txt` (game folder, rewritten each session once VR starts): VR swapchain size, then every 2 seconds the
  presents per second (desktop / left eye / right eye) and each kind of TAA resolve (area, textures, array slice, output
  target identity, camera position, jitter), plus the distance between the first two cameras (the IPD if they are the eyes).
- Frame log: automatic once 30 s into VR, or Ctrl+Shift+L (also the panel button). In VR it spans one VR frame (right eye
  submit to right eye submit, other presents marked) into `SWS_FrameLog_VR_<hhmmss>.txt`; copies and MSAA resolves are
  logged too, viewports show their offset and array views their slices.

## Pending
- **Resolution in the configurator for VR.** The DLSS target, the quality ratio and supersampling are derived from the
  monitor's resolution today (`device_data.output_resolution`, the configurator's display size). In VR the target is the
  per-eye resolution the runtime asks for (SteamVR's per-app resolution / supersampling), not the monitor. Decide how
  the configurator specifies it (read it from the runtime, from the game's eye textures, or let the user pick) and how
  the game's Resolution Scale maps to it.
- Per-eye DLSS: two feature instances (Luma creates one per device today), per-eye jitter and history.
- The upscaling path (post-TAA sprites, re-issued tonemap, final pass) for the VR frame.
- ReShade overlay with OpenComposite (it replaces `openvr_api.dll`); warn against OpenXR Toolkit upscaling on top of DLSS.
