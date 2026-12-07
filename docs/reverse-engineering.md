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
