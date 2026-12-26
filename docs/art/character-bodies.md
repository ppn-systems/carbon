# Character Bodies: Proportions, Silhouettes & Shared Rigs

Data-driven playable bodies (`resources/config/races.json`, [ADR-042](../adr/ADR-042-data-driven-races-body-types-and-character-looks.md), [ADR-005](../adr/ADR-005-data-driven-sprite-animation-and-combat-vfx-pipeline.md)). At 35 world units (chibi proportions), bodies differentiate by **torso outline, waist, and face cues** rather than limb length.

## 1. Rig Rules

1. **One skeleton**: Every body rig declares the same `bonePivots` (`root`, `cape`, `legLeft`, `legRight`, `body`, `armBack`, `armFront`, `head`, `headgear`, `aura`), enforced by `BodyRigParityTests`.
2. **Shared clips (`animationsFrom`)**: Secondary body rigs reference the race's primary rig via `"animationsFrom": "<primary>.cvg.json"` and declare no `animations` (no chains).
3. **Pivots may move, clips stay identical**: Relative bone transforms keep clips working identically across bodies.
4. **Bone-attached gear**: Weapons use `weaponGrip` per facing; modular armor scales by `torsoWidthScale`; pauldrons/boots follow arm/leg bones. In profile the arms of a modular rig turn about their own shoulders, and the far arm and leg are drawn a quarter of the way to the outline colour.
5. **Palette roles**: Skin and hair shapes use `"role": "skin"`, `"skinShadow"`, or `"hair"` from `races.json` (never hardcoded).
6. **Shared head**: Head/headgear pivots and face overlays stay aligned so hair and helmets fit all bodies.
7. **Silhouette test**: Distinct outline at 1× world scale.

## 2. Human Bodies (`designHeight: 34`, `worldHeight: 35`)

| Feature | Male (`base_hero.cvg.json`) | Female (`human_female.cvg.json`) |
| :--- | :--- | :--- |
| Torso / Hem | Trapezoid (±6.5 → ±5.4), hip belt | Hourglass (±5.4 → ±3.9 waist → ±5.4 hips), A-line hem (±8.2), waist sash |
| Limbs / Face | Arms ±6.2, legs 3.8 | Arms ±5.3 (12% slimmer), legs 3.4, outer eye lash flicks |
| Gear / Clips | `torsoWidthScale: 1`, owns clips | `torsoWidthScale: 0.85`, `animationsFrom: base_hero.cvg.json` |

## 3. The hero's look

One world pixel is one art pixel (about 1.5 design units at 900p). The light comes from the upper left, also when the figure is mirrored; a material has at most three values and one dark outline.

| Part | Rule | Code |
| :--- | :--- | :--- |
| Hair | Four styles, each a layer behind the body and a layer over the face; a hat cuts only the front layer, a great helm hides both. | `Characters/HairRenderer`, `HairModels` |
| Face | A pure function of clip, hurt weight, time and actor: blink every 2.4–5.5 s, wince for the whole hit window (160 ms), eyes shut when down or asleep, chewing while eating. | `Characters/FaceExpression`, `FaceRenderer` |
| Armour | `armorVisual.style` names the cut: head `cap`, `hood`, `greathelm`, `crown`, `circlet`, `horned`, `chitin`; chest `tunic`, `jerkin`, `cuirass`, `scale`, `robe`; legs `wrap`, `greaves`, `plate`, `skirt`, `apron`; feet `shoe`, `tall_boot`, `sabaton`. Styles differ by outline; values step from helmet (brightest) to boots (darkest). | `Characters/*ArmorPainter`, `*ArmorModels` |
| Forge and enchant | Forge tints the metal; an enchant colours the lit edge and sends motes. Neither touches the outline. | `Characters/ArmorFinish` |
| Cape | Worn with a chest piece: `armorVisual.capeColor`, or plain red. | `Characters/CapeRenderer` |
| Held item | The item's `heldRest` (`sword`, `shoulder`, `staff`, `bow`, `rod`; absent for in the hand): a sword up and forward, clear of the body (on the back seen from behind), axes and pickaxes on the shoulder, a fishing rod over the shoulder, a staff upright, a bow at the side. An attack leaves the rest pose in 40 ms. | `Characters/HeldRest` |
| Posing | What a modular rig adds to its clips (profile shoulders, run lean, carrying arm) is one class, used by the renderer and the weapon trail. A raised arm is drawn over the hair. | `Characters/RigPoser` |

On the Low preset the light and shade strips are not drawn; the shapes stay.

## 4. Adding a Body or Race & Review

1. Add `.cvg.json` under `resources/art/characters/` (`animationsFrom`, `torsoWidthScale`, `weaponGrip`), register in `catalog.cvg.json`.
2. Append body/options to `resources/config/races.json` (append-only ids) and add localization keys to `en.ini` / `vi.ini`.
3. Verify via `tools/screenshots/filmstrip.sh` (`hero_bodies.png`, `hero_styles.png`, `hero_armour.png`) and `tools/screenshots/capture.sh <out> '^body_'`.
