# 464 — The land below, drawn

> **Type:** feat
> **Scope:** `resources/art`
> **Depends on:** nothing. 459 and 460 put it into the world.
> **Declared paths:**
> - `resources/art/biomes/**`, `resources/art/props/**`, `resources/art/structures/**`, `resources/art/catalog.cvg.json`
> - `tools/assets/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`, `tests/architecture/**`, `tools/ci/test-seconds.json`
> - `docs/art/**`, `docs/screenshots/464-the-land-below-drawn/**`

## Context

ADR-227 (accepted; on branch `refactor/458-ground-for-a-second-depth` until 458 is merged) puts an underworld of four regions below the mines. This prompt draws its ground, its stones and its few plants, and the way down and up, while others write the code for it.

## Findings

- Verified: every art file needs a row in `catalog.cvg.json` (`ResourceTests`). The rows carry numbers, and the loader takes a number that no enum names yet. The last ones in use are prop 46, biome 15 and structure 87.
- Verified: `resources/art/README.md` holds the rules for biomes (`surface`, `decals`, cliffs), props (`groundShapes`, `canopyShapes`, `remnantShapes`, `light`) and structures in tile space.
- Verified: `cavern.cvg.json`, `glow_caps`, `crystal_cluster`, `basalt_pillar` and `ember_vent` are the nearest in the mines and on the surface. What is new must not be taken for them.

## Tasks

1. Four biomes: 16 `glowcap_forest` (blue-green moss, threads of light in the soil), 17 `sunless_shore` (pale silt and dark wet stone), 18 `crystal_forest` (violet stone with veins that glitter), 19 `sea_of_fire` (black crust with glowing cracks). Each has at least three tones of ground, its own decals, and its own rock for cliffs.
2. Twenty props, five a region; the first of each towers over the hero, the last is where its material is gathered later and shows a remnant when taken:

| Region | Ids, in the order of numbers |
| :--- | :--- |
| Glowcap Forest, 47 to 51 | `giant_glowcap`, `mossy_boulder`, `spore_pods`, `dripstone_cluster`, `glowcap_bed` |
| Sunless Shore, 52 to 56 | `drowned_pillar` (stone worn thin by water), `light_reeds`, `wave_worn_rock`, `shell_heap`, `pearl_clam` |
| Crystal Forest, 57 to 61 | `crystal_spire`, `crystal_fan`, `geode_boulder`, `singing_shards`, `resonant_vein` |
| Sea of Fire, 62 to 66 | `cinder_chimney`, `obsidian_blades`, `cooled_flow`, `ember_geode`, `slagheart_vein` |

3. Two structures: 88 `deep_shaft` (a round hole with worn steps and rope into blackness, pale breath rising from it; not the mine's ladder) and 89 `deep_ascent` (a stair of old stone with light falling on it from above), readable on the ground of every mine and every region.
4. The owner wants a land of stone and ore with few plants: only the caps, pods and reeds grow, all else is rock. The ores of today stand here too, so the ground of each region lets `iron_vein`, `gold_vein` and their kin be seen. What glows has its `light`. Each prop has two or three variants of palette or form, as the props near it do.
5. Let the tests take them in, and hold that the twenty props and the old ones can be told apart in solid black where the old tests ask it of their kind.

## Constraints

- No C# outside tests, no configuration and no localization: nothing of this appears in the game yet. To see it in the game while you draw, change your checkout locally and do not commit that.
- If a test demands a game entry for a row, say so in a blocker issue; do not weaken the test.
- Shapes a prop stay within what comparable props have: many of them stand in one frame.
- No old art file changes.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] A picture of each region as a small scene with its ground, rock, all five props and the hero for scale, dark and with a torch, and one of shaft and ascent. You have looked at each and improved it at least twice; the PR shows first and last.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

Run one `dotnet` command at a time.

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Painters, light and air of the regions, moving lava, sound (460, 462). Monsters (463). Where things grow (459, 461). Icons of items (461).
