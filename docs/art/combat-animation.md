# Combat Animation & Impact Feel

Vector-only hero attack animations, server timing alignment, and client-side impact feedback ([ADR-005](../adr/ADR-005-data-driven-sprite-animation-and-combat-vfx-pipeline.md)). The server stays authoritative; nothing here delays ticks, inputs, or hits.

## 1. Timing: Clips Follow the Server (`HeroAttackTiming`)

Every attack splits into **anticipation** (≤120 ms, shorter than monster telegraphs), **active** (overlaps `[1 tick, 1 tick + 150 ms]` at 20/30 Hz), and **recovery**:

| Attack | Anticipation | Active | Recovery | Total |
| :--- | ---: | ---: | ---: | ---: |
| Jab / Hook (bare hands, combo 1–2) | 50 / 70 ms | 80 / 90 ms | 170 / 180 ms | 300 / 340 ms |
| Slash / Backhand / Thrust (sword, combo 1–3) | 70 / 70 / 60 ms | 100 / 100 / 80 ms | 190 / 190 / 220 ms | 360 ms |
| Overhead (axe, pickaxe, building) | 110 ms | 90 ms | 220 ms | 420 ms |
| Bow / Staff cast | 100 / 90 ms | 60 / 80 ms | 200 / 210 ms | 360 / 380 ms |

## 2. Poses & Per-Weapon Combos

- **Pose-to-pose keyframes**: `Start` (`inOut`) → `Anticipation` (`out` snap into strike) → `Contact` (squash `scaleY≈0.94`, `scaleX≈1.05`, `out`) → `Follow-through` (head/cape lag 1 key, `inOut`) → `Recovery` (`inOut`).
- **Combos**: Bare hands alternate jab/hook; 1H weapons cycle forehand/backhand/thrust within 0.9 s; axes/pickaxes use overhead; bows draw/hold/release; staves raise and push.
- **Attachment & Commit**: Held item angle = arm angle + wrist curve; rig shifts up to 2.5 units toward aim during active window across all 8 facings. Without an attack the item takes the rest pose of its category ([character bodies](character-bodies.md) §3); an attack leaves it in 40 ms, contact frames and timing unchanged.
- **Locomotion**: walk and run have 8 keys (contact, down, pass, up for each foot); feet lift 2.6 units walking and 4 running, a run leans 12° where the lean can be seen (profile).

## 3. Impact Feel, Trails & Performance

- **§3.4 Impact**:
  - **Hit-stop (`HitStop`)**: 50–90 ms client-only pose freeze on attacker (`50 + up to 40 ms` by damage share); target flash holds; simulation/cooldown keep running.
  - **Screen shake (`TraumaShake`)**: Trauma `[0,1]` decays at `2.5/s`; offset = `trauma² × 3` units on world view only. Disabled completely when `Screen Shake on Hits` is off.
  - **Hit flash**: 120 ms white tint on target only; `Reduce Hit Flashes` scales to 35%.
  - **Particles**: Directional bursts from a fixed 256-particle pool, coloured by what was struck: flesh, wood, stone, bone, slime, spectral, ember or chitin (`impactMaterial` in each monster rig; `Reduce Flashes` leaves the bright glints out of all but flesh).
  - **Others' hits**: a hit by anyone else on a monster throws a half-size burst only (no hit-stop, shake or flash), at most 8 a frame and only on screen.
  - **Kills**: 1.6× the burst, and a stain for 6 s (at most 24, the oldest replaced). The `Low` preset shows no allies' bursts and no stains.
  - **Presentation timing**: Local hero hit feedback waits up to 120 ms until `HeroAttackPose.ImpactFraction`, then plays together; never obscures monster telegraphs.
- **§3.5 Trail**: Analytically sampled along weapon tip across active window + 60 ms fade (zero history buffers); tinted by item accent and forge tier (white / gold +1..+5 / cyan +6+).
- **§3.6 Performance**: Zero steady-state allocations (`stackalloc` poses/trails, fixed structs) inside existing `GeometryBatch` (12 draws/frame, ~3–5 ms CPU p50 on llvmpipe).

## 4. Tooling

- `tools/screenshots/filmstrip.sh [out_dir]` → renders `hero_attacks.png` offline along with skill and `anim_*.png` filmstrip pages (transitions, locomotion, walk cycles, hurt, death, jump, secondary motion).
- Clip switches cross-fade, hits add a hurt pose and capes and tails spring on top of the clip; the layer order and the rig fields are in [ADR-063](../adr/ADR-063-rig-animation-layering-model.md).
- `combat_fists` / `combat_sword` scenarios with `CARBON_FRAME_STATS=1200` measure steady-state CPU/alloc/draws.
