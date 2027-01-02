# The land below the mines

The art of the underworld of ADR-227: four regions and the ways between them. Its numbers are listed in `catalog.cvg.json`; the game does not name them yet, and `LandBelowArtTests` holds them by number.

## Numbers

| Region | Ground | Props, the first of each far taller than a hero, the last gathered |
| :--- | :--- | :--- |
| Glowcap Forest | 16 `glowcap_forest` | 47 to 51: `giant_glowcap`, `mossy_boulder`, `spore_pods`, `dripstone_cluster`, `glowcap_bed` |
| Sunless Shore | 17 `sunless_shore` | 52 to 56: `drowned_pillar`, `light_reeds`, `wave_worn_rock`, `shell_heap`, `pearl_clam` |
| Crystal Forest | 18 `crystal_forest` | 57 to 61: `crystal_spire`, `crystal_fan`, `geode_boulder`, `singing_shards`, `resonant_vein` |
| Sea of Fire | 19 `sea_of_fire` | 62 to 66: `cinder_chimney`, `obsidian_blades`, `cooled_flow`, `ember_geode`, `slagheart_vein` |

The ways are structures 88 `deep_shaft` and 89 `deep_ascent`.

## Rules

- It is a land of stone and ore. Only the caps, the pods and the reeds grow.
- The ore veins of the mines stand here too, so no ground takes their colours.
- The files are written by `python3 -I tools/assets/underworld_art.py` from `tools/assets/underworld/`. Change the drawing there. The script makes every polygon convex.

## On the ground and on the way

- Both ways are lit (`DeepWayLights`): the shaft breathes a cold glow and pale motes, the ascent takes a cold pale beam from far above.
- A change between the mine and the land below plays a film of the climb (`DeepClimbFilm`, drawn by the HUD over the screen): the hero on the rope, crystals in the rock going down, the miners' beams going up, then the view opens on the hero. Reduce Motion keeps a short fade. It does not hold the input, and a hidden HUD has none.

From play, and the two climbs frame by frame:

![The shaft in a mine and the ascent below](../screenshots/472-signs-of-the-deep/ground.jpg)

![The climb down](../screenshots/472-signs-of-the-deep/climb_down.jpg)

![The climb up](../screenshots/472-signs-of-the-deep/climb_up.jpg)

![The codex pages of the deep, in English](../screenshots/472-signs-of-the-deep/codex_en.jpg)

![The codex pages of the deep, in Vietnamese](../screenshots/472-signs-of-the-deep/codex_vi.jpg)

## Pictures

Dark on the left, with a torch on the right, the hero for scale. They are composed for review, not captured from play.

![Glowcap Forest](../screenshots/464-the-land-below-drawn/last_glowcap.jpg)

![Sunless Shore](../screenshots/464-the-land-below-drawn/last_shore.jpg)

![Crystal Forest](../screenshots/464-the-land-below-drawn/last_crystal.jpg)

![Sea of Fire](../screenshots/464-the-land-below-drawn/last_fire.jpg)

![The shaft and the ascent on the four grounds and in a mine](../screenshots/464-the-land-below-drawn/last_ways.jpg)

## The pieces of the ruins

The tall pieces of the underworld's ruins are painted by code (`World/Ruins/`) in the stones of the region's walls. The Root Flame is their only ornament, and only the ember bowl and the slit of a gate pillar give a light, a deep ember red.

![Every piece in both looks beside the hero, in the Glowcap Forest](../screenshots/481-pieces-of-the-vanished/ruin_pieces.png)

![The same pieces in solid black](../screenshots/481-pieces-of-the-vanished/ruin_pieces_black.png)

![The hearth, the column and the bowl in the four regions](../screenshots/481-pieces-of-the-vanished/ruin_regions.png)

![The codex's pictures of a home, a camp, a temple and the broken tower](../screenshots/481-pieces-of-the-vanished/ruin_codex.png)

![The deep ascent before and after](../screenshots/481-pieces-of-the-vanished/ruin_ascent.png)
