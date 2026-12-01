# Prompt #7 — Per-biome ambient particles (snow, ash/embers, spores, petals, sand)

## Findings & Evidence
- Verified: the only localized ambient particles are tree leaves — `FallingLeaves.Draw` (`desktop/Carbon.Desktop.Rendering/Atmospherics/FallingLeaves.cs:103`, called at `WorldSceneRenderer.cs:413`). Global weather is rain only (`Atmosphere.Rain`, `desktop/Carbon.Desktop.Rendering/Atmospherics/Atmosphere.cs:77-78`).
- Verified: biomes are `engine/Carbon.Maps/Biomes/BiomeType.cs` — incl. `MistySwamp = 5`, `DuneDesert = 6`, `TropicalJungle = 8`, `FrozenTundra = 9`, `VolcanicAshland = 10`, `AlpinePeaks = 11`, `BlossomWoods = 13`, `SkyAbyss = 14`.
- Verified: the renderer can read a tile's biome (`tile.Biome` in `desktop/Carbon.Desktop.Rendering/World/ChunkGeometryBaker.Surface.cs:119`).
- Verified pattern: `FallingLeaves.Sample(seed, slot, time, ...)` (`FallingLeaves.cs:68`) is a stateless deterministic particle function of time — reuse this style (no simulation state, no allocations).

> Scope: `desktop/Carbon.Desktop.Rendering/`, `tests/desktop/`. Client-only, cosmetic.

=== PROMPT START ===

# ROLE
Client Rendering / Environment VFX Engineer (Carbon desktop).

# GOAL
Screen-space-in-world ambient particles that match the biome under the camera, cross-fading over 1.5 s when the dominant biome changes:
- FrozenTundra, AlpinePeaks → snowflakes (white, slow fall, wind drift).
- VolcanicAshland → grey ash falling + rising orange embers (additive glow at night).
- MistySwamp, TropicalJungle → floating green-yellow spores (slow wander, faint glow at night).
- BlossomWoods → pink petals (tumbling, like leaves).
- DuneDesert → sand streaks blown horizontally (stronger with `WindField.Strength`).
- Others → none.

# TASKS
1. `desktop/Carbon.Desktop.Rendering/Atmospherics/BiomeParticles.cs`: `enum AmbientParticleKind { None, Snow, Ash, Embers, Spores, Petals, Sand }`, `static AmbientParticleKind[] KindsFor(BiomeType)` → use a static readonly lookup (no per-call allocation; return `ReadOnlySpan`).
2. Stateless sampler `static bool TrySample(AmbientParticleKind kind, int slot, float time, Vector2 viewMin, Vector2 viewMax, float wind, out Vector2 pos, out float size, out ColorRgba color)` — deterministic, wraps particles within the view rect (same approach as `AmbientLife.TryGetBird`, `Atmospherics/AmbientLife.cs:52`).
3. Dominant biome = biome of the tile under the camera centre, sampled at most 4×/s. Keep two weights (current/previous) for the 1.5 s cross-fade.
4. Draw after canopies (near `WorldSceneRenderer.cs:413`) with particle count by graphics quality: 0 / 60 / 140 (low/medium/high) — use the existing quality setting; if none, fixed 120. Embers & spores emit a small `PointLight` only on high quality and only at night (`nightFactor > 0.5`), cap 8 lights.
5. Suppress while underwater (existing `UnderwaterLook`) and in `TownHub` worlds except `SkyAbyss`-style cloud wisps are allowed if trivial — otherwise skip.
6. Tests `tests/desktop/Carbon.Desktop.Tests/BiomeParticlesTests.cs`:
   - `KindsFor_FrozenTundra_IsSnow`
   - `KindsFor_VolcanicAshland_IsAshAndEmbers`
   - `KindsFor_LushPlains_IsEmpty`
   - `TrySample_SameInputs_IsDeterministic`
   - `TrySample_PositionStaysInsideView`

# CONSTRAINTS
- Only `desktop/Carbon.Desktop.Rendering/` and `tests/desktop/`. Reading `BiomeType` from `engine/Carbon.Maps` is allowed (desktop already references engine).
- Zero per-frame heap allocations; no new textures required (geometry batch shapes are fine).
- Follow `csharp-style`, `performance-aot`, `testing-style`, `review-gates`. Zero warnings. Never ask; open an issue if blocked.

# DEFINITION OF DONE (DOD)
- [ ] `BiomeParticles.cs` exists; 5 named tests pass.
- [ ] Particle count never exceeds 140 per frame (assert via a const and a test or debug assert).
- [ ] `dotnet build tests/Carbon.Desktop.Tests.slnx -c Release` → 0 warnings/errors; `dotnet test` → no new failures.
- [ ] Commit `[exec/7]`; draft PR to `master`; PR body lists the biome→particle mapping.

=== PROMPT END ===
