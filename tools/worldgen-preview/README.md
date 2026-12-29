# Worldgen preview

Renders a macro view of the procedural overworld and prints biome area shares and point-of-interest counts. Use it
before and after any change to `engine/Carbon.Maps` generation.

```bash
dotnet run --project tools/worldgen-preview/Carbon.WorldgenPreview -c Release -- <seed> [halfTiles=6144] [stride=12] [out.png]
dotnet run --project tools/worldgen-preview/Carbon.WorldgenPreview -c Release -- 1337 6144 12 /tmp/seed1337.png
```

- Output: one pixel per `stride` tiles, covering `2 * halfTiles` tiles on each side of the origin.
- Each pixel is the biome colour, shaded by height level.
- Points of interest are framed squares:
  - yellow: river village
  - magenta: snow village
  - orange: desert village
  - green: swamp village
  - red: mountain shrine
  - white: other landmarks
- Lone places are marked and counted too: purple for an inn, white for a lighthouse, orange for a wreck, teal for a sunken temple.

The default run builds every river region in the window and takes one to two minutes.

`BiomeDistributionTests` (`tests/engine/Carbon.Maps.Tests`) guards the same climate balance in CI. It runs without
rivers, so it stays fast.
