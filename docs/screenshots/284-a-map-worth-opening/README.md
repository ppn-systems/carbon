# Prompt 284: a map worth opening

Before (left) and after (right), 1280x720 unless the name says otherwise.

| File | Shows |
| :--- | :--- |
| 01-world-map | unexplored plate, clouds and ragged edge; signs on the land |
| 02-village | village sign, hero arrow, rim |
| 03-snow | pines on tundra, scale bar in the status strip |
| 04-pins | one rank order for marks and names |
| 05-party | party mark and name |
| 06-far-zoom | farthest zoom, held within the atlas |
| 07-panned | hero off the map: the arrow on the rim |
| 08, 09, 10 | minimap in a village, a rift and a forest |
| 11-pins-vietnamese | Vietnamese (after only) |
| 12-village-ui-scale-150 | 1920x1080, UI scale 1.5 (after only) |

## Frame figures

`CARBON_FRAME_STATS=360`, River Village, hour 11, world map open; `p50 cpu_ms` of the third window; old and new builds run alternately on the cloud session's software renderer.

| Round | Before | After |
| :--- | :--- | :--- |
| 8 | 9.96, 9.82, 8.80 | 10.30, 10.18, 10.02 |
| 9 | 9.74, 10.38, 10.31 | 10.00, 10.87, 10.42 |
| 10 | 9.68, 12.16, 9.77 | 10.80, 10.70, 9.71 |

Median of 9: 9.82 → 10.30 ms (+0.48; the prompt allows +0.3). Draw calls 15 → 15, 0 B per frame, +3,700 vertices. The overshoot was accepted on #655.
