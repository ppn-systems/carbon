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

## Pictures

Dark on the left, with a torch on the right, the hero for scale. They are composed for review, not captured from play.

![Glowcap Forest](../screenshots/464-the-land-below-drawn/last_glowcap.jpg)

![Sunless Shore](../screenshots/464-the-land-below-drawn/last_shore.jpg)

![Crystal Forest](../screenshots/464-the-land-below-drawn/last_crystal.jpg)

![Sea of Fire](../screenshots/464-the-land-below-drawn/last_fire.jpg)

![The shaft and the ascent on the four grounds and in a mine](../screenshots/464-the-land-below-drawn/last_ways.jpg)

## Seen in the game

Each land has its own floor (three tones and marks of its own), rock, water and shore, colour of air, sound underfoot and ambience.

| Region | Floor | Water and shore | In the air | Footfall and ambience |
| :--- | :--- | :--- | :--- | :--- |
| Glowcap Forest | moss and specks | bright at the rim | spores, drips | grass, `amb_swamp` |
| Sunless Shore | ripples and shells | black, dark sand, no foam | mist, drips | sand, `amb_cave` |
| Crystal Forest | facets and veins | clear over crystal | glimmers, drips | snow, `amb_sky` |
| Sea of Fire | basalt joints | lava | ash | stone, `amb_volcanic` |

- Where two lands meet, the ground colour is a mean of the places round a corner, and tones and lines are read point by point along a ragged border; the single marks and the rock are taken from a place a few tiles off.
- What glows lights the ground and the hero. The nearest 24 lights are kept, and the farthest of them fade over 96 world units, so none pops (`NearestLights`). In software GL the frame cost rose little up to 16 lights and clearly at 28.
- The land below stays dark: the floor is not lifted. A thin pale line in the colour of the land lies where rock meets floor and round the head of a standing thing that blocks the way, so that both are told from the floor where no light reaches.
- Rock far from any floor shows faint shapes of the caves beyond.
- The shaft draws the air down. For a moment after a climb, grit falls in the beam of the ascent, or cold breath rises from the shaft.
- Low leaves out bubbles, specks and glints and gives less light at the banks; the glows of clustered props still read as a soft haze there. Reduce Motion holds everything still.
- The brightest frame (Glowcap Forest, High) is about 210 000 vertices in 17 draws; `smoke_deep` holds it to 260 000 and 21. That is under the budget of the heaviest surface scene and over that of the night scene.

The scenes `deep_*` of `tools/screenshots/scenarios.txt` take these pictures.

Before, after and after with a torch, from one spot:

![Glowcap Forest in play](../screenshots/460-the-look-of-the-deep/glowcap.jpg)

![Sunless Shore in play](../screenshots/460-the-look-of-the-deep/shore.jpg)

![Crystal Forest in play](../screenshots/460-the-look-of-the-deep/crystal.jpg)

![Sea of Fire in play](../screenshots/460-the-look-of-the-deep/fire.jpg)

![Where the Crystal Forest meets the Sea of Fire](../screenshots/460-the-look-of-the-deep/border.jpg)

![The shaft and the ascent](../screenshots/460-the-look-of-the-deep/ways.jpg)

Five frames of each region, one row each:

![Motion of the four lands](../screenshots/460-the-look-of-the-deep/motion.jpg)

The water of each land has a curved shore with a bank in the land's own colours, and two lands meet in ragged patches, not along the sides of tiles (top row Glowcap Forest and Sunless Shore, below Crystal Forest and the seam of Sunless Shore and Glowcap Forest).

![Three shores and one seam of the underworld](../screenshots/460-the-look-of-the-deep/shores.jpg)

Without a torch, before and after the edges (Glowcap Forest, Sunless Shore, Crystal Forest, Sea of Fire):

![The four lands without a torch, before and after the edges](../screenshots/460-the-look-of-the-deep/dark.jpg)
