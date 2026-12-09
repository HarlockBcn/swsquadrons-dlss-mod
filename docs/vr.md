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

## Phase 1 results (2026-12-08, SteamVR, RTX 4080 SUPER)
- Eye render size 2916x2936 (ReShade's side-by-side 5832x2936), 60 frames/s: 2 TAA resolves per frame, both with
  the same permutation (`CS 346192B3`) and the same area.
- The eyes are rendered one after the other with shared textures: same depth (t0), velocity (t1) and resolved color
  target (u3); each eye has its own history (t4/u4) and velocity magnitude (t2/u0). The scene color input (t3) may be
  shared too. Both eyes get the same jitter in a frame. The two cameras are 0.065 apart (the IPD in metres).
- Per eye after the TAA: `VS ECE610C8 PS 42D55524` copies the resolved scene into a new target (post-TAA pass), then
  the bloom chain, then the same tonemap as in flat mode (`PS 9D6E1613`, 33^3 LUT) into a per-eye RGBA8 image, then
  the UI (a 1920x1080 texture, `PS 1C01D3DF`) is drawn over it.
- End of the frame: `VS CA6A2703 PS 153450C3` draws both eye images into the game's own 5832x2936 side-by-side
  texture and the left eye into the desktop mirror (1280x720); the two submits use that texture with per-eye bounds.
- The desktop window still presents once per frame (60/s), between the submits and the next frame's rendering.
- ReShade's VR hook doesn't survive the game restarting OpenVR in the same session (`VR_ShutdownInternal` then
  `VR_InitInternal2`): afterwards the game keeps rendering and submitting both eyes, but ReShade creates no VR swapchain
  again (no VR presents, no overlay in the headset). VR must be detected without relying on it.
- 30 s into VR, right after the automatic frame log, the game shut OpenVR down, resized its window to 1280x720 and
  re-initialized OpenVR 30 s later (whether the capture's long frame caused it is unconfirmed).

## Phase 2: DLAA per eye (in testing)
- VR mode is recognized from the frame itself, independent of ReShade: two resolves of the same area per frame (the
  desktop present delimits frames) from cameras 0.02-0.3 apart; 3 such frames switch it on, 60 frames without switch
  it off. In VR mode only those two resolves are replaced; the first is eye 0, the second eye 1.
- Eye 0 uses Core's DLSS instance; eye 1 a view of it (`SR::SuperResolutionImpl::CreateView`: its own NGX feature and
  history, sharing the NGX runtime initialized once per device) with its own output texture. The view is destroyed
  when the SR type changes and before Core deinitializes SR on device destruction.
- Each eye is DLAA in place (DLSS output = the eye's render size, copied into u3 with RCAS), so everything after the
  TAA (bloom, tonemap, UI, side-by-side composition) is the game's. The mip LOD bias applies as in flat DLAA.
- The frame log's frame boundary is the desktop present in VR too; no automatic capture any more (Ctrl+Shift+L).
- Verified 2026-12-08 (SteamVR, 2916x2936 per eye, preset K): VR mode on, 2 DLSS draws per frame, no failures, both
  eyes replaced in order; VR mode switched off during a loading screen (no TAA) and back on after it. Frame rate 59.2
  on average over ~6 minutes (capped at 60), 2 second averages down to ~51, momentary drops to the 40s. No baseline with
  the native TAA at this resolution yet; DLAA's cost at 2 x 8.6 MP per frame (transformer preset) is unmeasured.

## Phase 1 diagnostics build
- While ReShade's VR swapchain exists, every TAA resolve is left to the game (no DLSS) and recorded.
- `SWS_VRDiag.txt` (game folder, rewritten each session once VR starts): VR swapchain size, then every 2 seconds the
  presents per second (desktop / left eye / right eye) and each kind of TAA resolve (area, textures, array slice, output
  target identity, camera position, jitter), plus the distance between the first two cameras (the IPD if they are the eyes).
- Frame log: automatic once 30 s into VR, or Ctrl+Shift+L (also the panel button). In VR it spans one VR frame (right eye
  submit to right eye submit, other presents marked) into `SWS_FrameLog_VR_<hhmmss>.txt`; copies and MSAA resolves are
  logged too, viewports show their offset and array views their slices.

## Phase 3: upscaling per eye (verified 2026-12-08: looks right and sharp)
- At `GstRender.ResolutionScaleVR` 0.667 the game renders and submits smaller eyes (1944x1960 instead of 2916x2936,
  side-by-side 3888x1960); the compositor stretches them. Per eye: TAA, sometimes the post-TAA pass, bloom, the same
  tonemap into an RGBA8 eye image, the UI (`PS 1C01D3DF`) over it; at the end `PS 153450C3` composes both eyes into the
  side-by-side texture the game submits (relative bounds), and the left eye into the mirror window.
- DLSS's target is the runtime's recommended eye size (`IVRSystem::GetRecommendedRenderTargetSize` through the game's
  openvr_api.dll), what the game renders at 100%.
- ~~The side-by-side texture is created at 2 x target when the game asks for it smaller~~ (replaced 2026-12-09, see
  "Presentations" below: the creation-time match also caught other textures). The composition draws (from an eye image
  into a texture twice its width) run natively and again into our "twin" of that texture (2 x target, the game's format)
  over its whole area, with our eye images (the game's own, stretched, for an eye that isn't ready). With both eyes in
  it, the hooked `IVRCompositor::Submit` (vtable index 5 of `IVRCompositor_026`, through the game's openvr_api.dll)
  hands the twin to the runtime instead of the game's texture, with the game's relative bounds. The hook is installed
  once the recommended size is known and re-installed when no submit went through it for 3 s in VR (OpenVR restart).
  Upscaling needs the hook; the game's own texture stays valid (mirror, frames without both eyes).
- Per eye: DLSS render -> target into the eye's own output; the post-TAA pass/draws are snapshotted (their delta to the
  TAA output is added upsampled, as in flat mode); the tonemap is re-run at the target size on that image into our eye
  image, and the draws into the game's eye image after it (the UI) again into ours. Without DLSS that frame the
  composition stretches the game's own eye images.

- VR's UI (`PS 1C01D3DF`, menus and HUD on a cylinder) positions itself from `SV_Position x g_invTexSizeX/Y` (cb0
  offsets 44/48, the render size): re-run at the target size it came out scaled (first test: VR "looked wrong" with
  DLSS, fine without). Its constants are read (CB ring or an on-demand shadow of the small DISCARD-mapped CB) and
  re-bound with the target size's inverse texel size; unreadable constants or any other draw into the eye image leave
  that eye to the game's image for the frame. The tonemap (`VS ABF28E74`) and composition (`VS CA6A2703`) vertex
  shaders map pixel positions with `invPixelSize` (the game's sizes) to NDC, so a scaled viewport is enough for them.
- Verified 2026-12-08 (target 3072x3264, render 2048x2176, preset K): every frame 2 DLSS upscales, 2 tonemaps, 2 UI
  draws, 2 compositions with our eye images, no fallbacks, in the pause menu, in flight and in the main menu. DLSS
  ~1.8 ms per eye. 72 fps steady in stretches with the monitor at 75 Hz (60 where the monitor was at 60 Hz).
- Post-TAA draws in flight reach 20 per eye. The scene snapshot is taken once, right before the first draw/dispatch
  that isn't another draw into the same scene (or at the present), instead of a full copy after each draw (flat
  upscaling uses the same path). Verified 2026-12-08 in VR (Virtual Desktop 90 Hz) and in flat (1.5x Quality):
  same image, lens flares and glows intact.

## Presentations (ship introductions) with upscaling (2026-12-09)
- Symptom: with DLSS upscaling in VR, only the ships' lights and engines showed in the presentations; fine with DLAA
  and without DLSS. Frame log `SWS_FrameLog_VR_020820.txt` (VR scale 0.667, target 2928x2936).
- These scenes have no TAA (no DLSS). The game renders the ship mono at 3904x1960 (2 eyes wide at the render scale),
  deferred (RGBA8 G-buffer + 3904x1960 depth), tonemaps it (`PS 9D6E1613`) into an RGBA8 "cinema" texture, a DOF at
  1952x980 (`PS CE88958D`/`87866905`, composited by `PS 3416CED0`), then per eye `VS FA088C75 PS 9A5D520D`
  (`g_cinemaTexture` + `g_overlayTexture`, the UI cylinder: ray/cylinder intersection, normalized coordinates, a full
  screen triangle, `g_invTexSizeX/Y` unused) into the 1952x1960 eye image, then the usual composition.
- Cause: the creation-time enlargement matched the G-buffer, cinema and DOF textures too (RGBA8 render targets two
  "eyes" wide; 5 enlarged when the presentation started). The G-buffer at 5856x2936 no longer matched its 3904x1960
  depth buffer, so D3D11 rejected the game's OMSetRenderTargets: the ship draws had no target (the log shows no RT/DS
  for them). The lights are sprites drawn into the scene directly: they survived.
- Fix: no texture is enlarged any more (twin + submit hook, above). The cinema projection is re-run at the target size
  into our eye image (any other draw into that eye image afterwards leaves the eye to the game's image), so the
  presentation reaches the headset at 2928x2936 per eye from the 3904x1960 cinema instead of 1952x1960 stretched.
- Verified 2026-12-09 (Quality, target 2928x2936, ~2.5 min: flight, a presentation, flight again): the user saw the
  ships in the presentation. Hook installed once at VR start (no re-install needed), 3 twins (game 3904x1960 -> ours
  5856x2936). Flight: every frame 2 DLSS upscales, 2 tonemaps, 2 UI, 2 compositions with our eye images, no fallbacks.
  Presentation (~12 s): `cinema 2`, 2 compositions with our eye images. Of 17831 submits, 16739 were ours; the other
  1092 were a ~12 s loading screen (no TAA, no cinema, GPU frame 0.2 ms: the game's texture as is, like vanilla).
  ReShade's VR swapchain follows the submitted texture (5856x2936 ours, 3904x1960 during the loading screen).

## Frame rate and timing
- The mod measures its DLSS work (DLSS + the RCAS copy) per eye with GPU timestamps (ring of 6 frames, read back
  without waiting): average in the panel, average and maximum per 2 second window in `SWS_VRDiag.txt`.
- Both sessions (phase 1 with the native TAA, phase 2 with DLAA) ran at exactly 60.0 frames/s with Virtual Desktop set
  to 72 Hz, so the 60 cap isn't DLSS's. Its source is unknown (the profile has `GstRender.VSyncEnabled 0` and
  `GstRender.FullscreenRefreshRate 60`; the desktop mirror window, SteamVR or Virtual Desktop may pace it).
- Measured 2026-12-08 (DLAA, 2916x2936 per eye, Virtual Desktop 72 Hz, RTX 4080 SUPER), GPU time of DLSS + RCAS per
  eye, 2 second averages: preset K ~1.7-2.0 ms (frame rate stays at 60), M ~5.8 ms (up to ~7.6 ms; frame rate drops
  to ~48, momentarily ~40), E (CNN) ~0.95 ms (60). Without DLSS: 60, with the same occasional one-off dips (the game's).
  Preset M is about 3x K at this size: K is the quality choice for VR DLAA, E the cheap one.
- Whole frame GPU time (2026-12-08, all builds: panel; development builds: `GPU frame` line in every `SWS_VRDiag.txt`
  window): timestamps at the frame's first draw/dispatch (the game records everything on the immediate context) and at
  the present, read back with the DLSS ones. It leaves out the wait between frames (the window present, OpenVR's
  pacing) but includes GPU idle gaps inside the frame (CPU bound) and VR compositor preemption. It compares settings
  when both reach the headset's frame rate (same fps, different headroom). `SWS_VRDiag.txt` of the previous session is
  kept as `SWS_VRDiag_prev.txt` (moved when the new session writes its first line).
- DLSS Quality 67% in VR (2026-12-08, Virtual Desktop 90 Hz, render 1952x1960 -> 2928x2936 per eye, preset K): DLSS
  ~1.55-1.6 ms per eye; 60 fps until skip mirror was turned on (monitor 60 Hz), then 88.5-90. The user saw it slightly
  worse than DLSS off at 100% in Virtual Desktop's overlay; that session's log was overwritten, so the GPU frame time
  above was added to compare the two.
- Off (native TAA, 2928x2936) vs Quality 67% (DLSS K, 1952x1960 -> 2928x2936), 2026-12-08, Virtual Desktop 90 Hz, skip
  mirror on, ~2 min each, GPU frame time (2 second averages): menu before the mission (same scene) 6.64 vs 7.28 ms,
  mission 6.98 vs 8.03 ms; both 89-90 fps. DLSS itself 2 x 1.58 ms per frame: rendering at 67% saves ~2-2.5 ms, less
  than DLSS adds, so Quality costs ~0.6-1 ms more than native TAA at 100% on this GPU. Headroom left at 90 Hz (11.1
  ms): ~4 ms off, ~3 ms Quality. In VR, DLSS here is for image quality, not frame rate (it would only gain frames where
  native 100% misses the headset's rate: a weaker GPU or a higher headset resolution).
- The second eye's measurement sometimes jumps to 6-7 ms for 10-20 s stretches while the first eye stays steady (also
  with E, whose real cost is ~1 ms): likely the VR compositor (72 Hz, high priority) preempting the GPU inside that
  timestamp window, as the frame rate doesn't change. Read the first eye's figure as DLSS's cost.
- **The 60 cap was the desktop monitor (60 Hz).** The game presents its window (the VR mirror, a windowed blt-model
  swapchain: 1280x720, 3 buffers, `DXGI_SWAP_EFFECT_DISCARD`, max frame latency 1) once per frame, and that present is
  paced by the monitor. With the monitor at 75 Hz (2026-12-08, Virtual Desktop 72 Hz) the game ran up to 71.5 fps:
  median 69 without DLSS, 63.5 with DLSS E (scenes not identical), GPU bound below 72. The window's Present call still
  takes 2-3 ms on average (spikes 10-20 ms). Recommendation for VR: a monitor refresh rate at or above the headset's.
- No mirror (investigated 2026-12-08): the game has no PC option for it. The executable's `VrSettings.SocialScreenMode`
  (Off/Mirroring/Separate) is typed `PsVrSocialScreenMode`, PSVR's social screen; probably ignored on PC. Hiding or
  minimizing the window is risky (Frostbite's focus-loss input quirks, the panel lives there). What matters is the
  window's Present waiting for the monitor, not drawing the mirror (1280x720, negligible).
- Window Present hook (all builds since "skip mirror"; diagnostics in development builds): the game's window Present/Present1 is hooked in DXGI itself (below
  ReShade, which passes the game's arguments through) on the window swapchain's creation. Every 2 second VR window in
  `SWS_VRDiag.txt` gets a `window Present` line: presents per second, the sync interval the game asked for, the flags,
  the time inside DXGI's Present (ReShade's present to finish_present also includes its own work), results, and the
  same for flat mode before VR. Test mode, VR only (panel Diagnostics or Ctrl+Shift+M, logged): the game's, don't wait
  (sync interval 0), or skip (the window isn't presented and keeps its last image; pacing is then OpenVR's).
- Results 2026-12-08 (Virtual Desktop 90 Hz, monitor 60 Hz, borderless window, native TAA at VR scale 0.667): the game
  presents the window with sync interval 0 and no flags (flat mode uses 1 most of the time), yet the call blocks
  ~10-15 ms inside DXGI every frame: the blt-model window is throttled to the monitor by DWM. So "don't wait" changes
  nothing (60 fps). "Skip": 89-90 fps, the window's Present 0.06 ms, the mirror frozen on its last image; back to 60
  as soon as the game's mode is restored. No side effects reported in a short flight.
- With the game in exclusive fullscreen (`GstRender.FullscreenEnabled 1`, `FullscreenMode 0`) the headset showed only
  SteamVR's background although the game submitted both eyes at 60/s: in VR the window went from 1280x720 windowed
  (every present occluded) to 1920x1080 exclusive fullscreen. Borderless (`FullscreenEnabled 0`, `FullscreenMode 2`)
  works. One session each so far.
- The game has its own VR render scale, `GstRender.ResolutionScaleVR` (1.0 here), separate from the flat
  `GstRender.ResolutionScale`, and VR quality settings with a `_VR` suffix.

## Pending
- The game's window (the mirror) must keep the focus in VR, or the game may stop working properly (controls): noted in
  the configurator's VR section and the README.
- "Skip mirror" (`SWS_VRSkipMirror`, default off, all builds; Ctrl+Shift+M or the panel, saved): longer test pending
  (input/HOTAS, loading screens, OpenVR restarts). The panel only updates in the window while the mirror is shown.
- ~~VR quality mode in the configurator~~ done (`SWS_VRQualityMode`, writes `GstRender.ResolutionScaleVR`).
- VR resolution factor (`SWS_VRResolutionFactor`, 2026-12-08, untested in game): DLSS's VR target = recommended eye size x
  factor (per axis, 1.0-3.0, lowered to keep the side-by-side texture within 16384 wide), read at start; the configurator
  writes `ResolutionScaleVR` = factor x ratio (Off: the factor, native supersampling by the game). Virtual Desktop can only
  raise its resolution in VDXR (OpenXR), not through SteamVR, hence the factor. To verify: whether the game accepts
  `ResolutionScaleVR` above 1.0 (if it clamps, DLAA/Off with a factor render at 1.0 and DLSS upscales instead; Off stays
  at 1.0), the compositor/Virtual Desktop taking larger submitted eyes, memory at high factors. Diagnostics: the `VR
  target` line shows recommended x factor; the panel shows it too.
- First run 2026-12-08 (factor 1.2, Quality, preset K, Virtual Desktop 90 Hz, skip mirror): works. Target 3514x3523
  (2928x2936 x 1.2), game render 2344x2352 (`ResolutionScaleVR` 0.8), side-by-side enlarged 4688x2352 -> 7028x3523, no
  fallbacks. DLSS 2.23 ms per eye, GPU frame 10.6 ms avg (12.0 max window), 78.9 fps avg: GPU bound below 90.
- Startup crash seen 5 times on 2026-12-08 (13:15, 13:57, 15:00, 15:18 x2), also once without the add-on loaded (13:15):
  the game raises `0x887A0020` (DXGI_ERROR_DRIVER_INTERNAL_ERROR) ~17 s after start; ReShade logs `Failed to create empty
  texture resource!` right after the window swapchain (1280x720) is created, so the device is already failing then. No
  SteamVR client loaded in those dumps, but the next launch (also without SteamVR open) worked. Intermittent, cause
  unknown; the game's dumps are in `Documents\STAR WARS Squadrons\CrashDumps`.
- User notes (README): ~~select DLSS before entering VR~~ (no longer needed since the submit hook, 2026-12-09); set the monitor's refresh rate at or above the headset's (the mirror window paces the game); prefer preset K (M costs
  ~3x in VR).
- ReShade overlay with OpenComposite (it replaces `openvr_api.dll`); warn against OpenXR Toolkit upscaling on top of DLSS.
