# Frame figures

`CARBON_FRAME_STATS=360`, Vietnamese client, software GL in a cloud container, three runs each. Base is master `72d1d054`, branch is that master with this work. The CPU figure is the p50 of the last 120-frame window, in ms.

| Scene | Base CPU p50 | Branch CPU p50 | Median change | Draw calls, median |
| :--- | :--- | :--- | :--- | :--- |
| water_swim | 8.76, 8.82, 8.86 | 8.77, 8.54, 8.55 | -0.27 | 15, 15 |
| body_swim_male | 8.78, 8.60, 8.79 | 10.95, 8.61, 8.82 | +0.04 | 15, 15 |
| sea_moonlight | 12.77, 11.75, 12.33 | 11.92, 12.30, 12.14 | -0.19 | 16, 16 |
| fish_bite_shore (2 base and 2 branch runs; the client gave no capture in the third) | 8.98, 9.00 | 9.01, 8.74 | -0.11 | 15.0, 14.7 |

Allocation is 0 or 1 B a frame in these scenes on both sides. In scenes that cross new chunks or hold a moving boat it differs from run to run on both sides.
