# Character Bodies: Proportions, Silhouettes & Shared Rigs

Data-driven playable bodies (`resources/config/races.json`, [ADR-042](../adr/ADR-042-data-driven-races-body-types-and-character-looks.md), [ADR-005](../adr/ADR-005-data-driven-sprite-animation-and-combat-vfx-pipeline.md)). At 35 world units (chibi proportions), bodies differentiate by **torso outline, waist, and face cues** rather than limb length.

## 1. Rig Rules

1. **One skeleton**: Every body rig declares the same `bonePivots` (`root`, `cape`, `legLeft`, `legRight`, `body`, `armBack`, `armFront`, `head`, `headgear`, `aura`), enforced by `BodyRigParityTests`.
2. **Shared clips (`animationsFrom`)**: Secondary body rigs reference the race's primary rig via `"animationsFrom": "<primary>.cvg.json"` and declare no `animations` (no chains).
3. **Pivots may move, clips stay identical**: Relative bone transforms keep clips working identically across bodies.
4. **Bone-attached gear**: Weapons use `weaponGrip` per facing; modular armor scales by `torsoWidthScale`; pauldrons/boots follow arm/leg bones.
5. **Palette roles**: Skin and hair shapes use `"role": "skin"`, `"skinShadow"`, or `"hair"` from `races.json` (never hardcoded).
6. **Shared head**: Head/headgear pivots and face overlays stay aligned so hair and helmets fit all bodies.
7. **Silhouette test**: Distinct outline at 1× world scale.

## 2. Human Bodies (`designHeight: 34`, `worldHeight: 35`)

| Feature | Male (`base_hero.cvg.json`) | Female (`human_female.cvg.json`) |
| :--- | :--- | :--- |
| Torso / Hem | Trapezoid (±6.5 → ±5.4), hip belt | Hourglass (±5.4 → ±3.9 waist → ±5.4 hips), A-line hem (±8.2), waist sash |
| Limbs / Face | Arms ±6.2, legs 3.8 | Arms ±5.3 (12% slimmer), legs 3.4, outer eye lash flicks |
| Gear / Clips | `torsoWidthScale: 1`, owns clips | `torsoWidthScale: 0.85`, `animationsFrom: base_hero.cvg.json` |

## 3. Adding a Body or Race & Review

1. Add `.cvg.json` under `resources/art/characters/` (`animationsFrom`, `torsoWidthScale`, `weaponGrip`), register in `catalog.cvg.json`.
2. Append body/options to `resources/config/races.json` (append-only ids) and add localization keys to `en.ini` / `vi.ini`.
3. Verify via `tools/screenshots/filmstrip.sh` (`hero_bodies.png`) and `tools/screenshots/capture.sh <out> '^body_'`.
