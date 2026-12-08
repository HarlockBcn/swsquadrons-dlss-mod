# Star Wars Squadrons - TAA reverse-engineering notes

Findings from the shader dumps and in-game tests (game build installed 2026-12, DX11 renderer).

## TAA resolve
- Compute shader with ~276 permutations, detected at runtime by reflection names
  (`g_historyInputTexture0`, `g_velocityTexture`, `g_outputTexture0`, `g_invJitteredViewProjection`).
- Bindings: t0 depth (reverse-Z), t1 velocity (float2), t2 history velocity magnitude, t3 scene color (linear HDR),
  t4 history; u0 velocity magnitude, u3 resolved color, u4 history output.
- Scene color is linear HDR with values up to ~100 (history is log-encoded: `(log2(c + 0.001526) - log2(100)) / 16 + 1`).

## Motion vectors
- `g_velocityTexture` holds full motion (camera + objects) in NDC, current -> previous.
- History UV = `uv - velocity * (0.5, -0.5)` -> DLSS MV scale `(-0.5 W, +0.5 H)` (same as Mass Effect Andromeda).
- The resolve dilates by picking the velocity of the closest depth (reverse-Z max) in a 3x3 cross.

## Constants (cb0, 320 bytes, in a large NO_OVERWRITE dynamic CB ring)
| Offset | Field |
|---|---|
| 0 | `g_width`, `g_height` (the resolve's real area; targets may be padded, e.g. 1009 -> 1012) |
| 128 | `g_invJitteredViewProjection` |
| 192 | `g_invUnjitteredViewProjection` |

## Jitter
- `J = inverse(invJittered) * invUnjittered` = identity + clip translation `(J[0][3], J[1][3])`.
- The register layout is chosen per frame by J's structure (the transposed read yields ~0 jitter and must be rejected).
- 64 distinct phases over 64 frames, covering the full +/-0.5 px range (TAA High).
- DLSS jitter: `x = -j.x * 0.5 W`, `y = +j.y * 0.5 H` (verified: Y sign matters most, X slightly).

## Resolution
- Windowed: the window client area can differ from the render size (maximized 1920x1009 window renders at 1920x1012).
- `GstRender.EnableDynamicResolution` is not in the PC menu and must be 0 (profile file, ANSI encoded).

## Image quality
- The game's TAA sharpens its output (`GstRender.TemporalAASharpening`); DLSS doesn't: RCAS after DLSS, scale-independent
  (per 3x3 neighbourhood normalization), bounded overshoot.
- Texture mip LOD bias -1 at DLAA (NVIDIA guidance) on anisotropic material samplers only (not shadow comparison samplers).

## Upscaling (render scale < 100%)
Frame order at a reduced render scale (e.g. 67%: 1288x724 -> 1920x1080):
1. TAA resolve (render res) -> scene texture (R11G11B10, **11 mips**: copy it with `CopySubresourceRegion` of mip 0,
   `CopyResource` silently fails against a 1-mip copy).
2. 4 draws into the scene (lens flares / glow sprites, depth tested).
3. Bloom compute chain (it also writes into / reuses the scene texture) + exposure histogram + bloom pyramid.
4. Tonemap `PS 9D6E1613`: scene + bloom + 33^3 LUT -> render res R10G10B10A2. Samples with normalized UVs (resolution independent).
5. UI at output res.
6. Final pass (scene + UI -> swapchain): at 100% the 1:1 permutation (`CS 852A74B4`), below 100% the separable 4-tap
   resample permutation (`CS 1BA6FF72` SDR, `CS 9D90C83C` scRGB/fp16 swapchain). The resample can't do a 1:1 copy safely
   (64 groupshared source texels per 64 outputs + 3 filter taps).

The mod: DLSS at output res; sprites = (scene right after the post-TAA draws) - (TAA copy), upsampled and added; the tonemap is
re-issued at output res on that image; the final pass is replaced by `Luma_SWS_FinalComposite.hlsl` (transcription of the 1:1
permutation, output mode per permutation). Result at 67%: same colors as TAA, ~20-30% more detail.

Supersampling (`SWS_SuperSampling`): DLSS's target = display x factor. The game renders at factor x ratio (its Resolution
Scale may exceed 100%):
- render below the target: the upscaling path above with DLSS at the target size; `Luma_SWS_FinalComposite.hlsl`
  downsamples the target size tonemap to the display (Catmull-Rom stretched by the scale, clamped to the footprint's range).
  At exactly 100% render scale the game uses the 1:1 final permutation (`852A74B4`, SDR only so far), also replaced.
- render at/above the target (DLAA + supersampling, or the factor lowered live): DLAA in place, then the game's own tonemap
  target is downsampled by the same replaced final pass. Unknown final permutations there are left to the game (its own
  resample), not latched as unsupported.
- The mip LOD bias uses DLSS's output size (log2(render / DLSS output) + `SWS_LodBias`).
- Windowed mode: the final pass is a pixel shader draw into the swapchain (`VS FA088C75 PS 500ABCFD`, resample SDR, with an
  optional 3D display mapping LUT on t9 behind dynamic branch flag 2), replaced by the shader's `main_ps` entry point.
- Fullscreen: the game creates an fp16 swapchain (even with Windows HDR off) and asks for exclusive fullscreen. Luma's
  default flip model + fullscreen block made it quit at boot, so the module leaves the swapchain vanilla
  (`DISABLE_SWAPCHAIN_FLIP_MODEL`, `prevent_fullscreen_state = false`).
- Verified 2026-12-08: fullscreen 1.5x Quality and 2.0x DLAA, windowed 1.5x Quality.
