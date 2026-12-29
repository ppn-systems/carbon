# Carbon Benchmarks

BenchmarkDotNet micro-benchmarks for hot paths ([ADR-061](../../docs/adr/ADR-061-benchmarkdotnet-for-hot-path-benchmarks.md)).
CI only builds this project; run it locally, on an idle machine, in Release.

```bash
# list benchmarks
dotnet run -c Release --project tools/benchmarks/Carbon.Benchmarks -- --list flat

# run all, or filter by class/method
dotnet run -c Release --project tools/benchmarks/Carbon.Benchmarks -- --filter '*'
dotnet run -c Release --project tools/benchmarks/Carbon.Benchmarks -- --filter '*SpatialHashGrid*'

# quick smoke run (one iteration each, numbers are not meaningful)
dotnet run -c Release --project tools/benchmarks/Carbon.Benchmarks -- --filter '*' --job dry
```

Reports land in `BenchmarkDotNet.Artifacts/` under the working directory. For a hot-path change, run the affected
benchmark on `master` and on your branch and put both tables in the PR.

| Class | Hot path |
| :--- | :--- |
| `MovementSystemBenchmarks` | `MovementSystem.Update`, one fixed tick |
| `SpatialHashGridBenchmarks` | `SpatialHashGrid2D` AoI queries and cross-cell updates |
| `SpatialHashGridRegionBenchmarks` | `SpatialHashGrid2D` region queries on a sparse grid, and one as wide as a player sees |
| `WorldCollisionBenchmarks` | `ChunkWorld2D` circle collision, raycast and tile reads |
| `PathfindingBenchmarks` | `GridPathfinder.FindPath` over `ChunkWorld2D`: open ground, a village, an unreachable goal |
| `ChunkGenerationBenchmarks` | `ProceduralWorldGenerator.PopulateChunk`, one warm chunk |
| `ChunkStreamingBenchmarks` | One player crossing a chunk among 200 others (streamer only, terrain stubbed) |
| `WorldTickBenchmarks` | One engine tick of a populated world |
| `OverlapBenchmarks` | The circle overlap query over entities |
| `EntityLifeBenchmarks` | Spawning and despawning entities |
| `EntityDeltaBatchBenchmarks` | `EntityDeltaBatchEvent` serialize / deserialize |
| `ShapeDrawingBenchmarks` | Vector shapes into triangles: a hero, monsters and trees into a frame's batch, biome details into a chunk mesh |
| `ChunkBakeBenchmarks` | One terrain chunk on open land, a shore with cliffs and a village: its geometry, and the rebake of a changed chunk (no driver behind the GL) |
| `HouseSurveyBenchmarks` | The client's house survey of a village after a door there changes, and after a wall goes up far away |

Add a benchmark as an unsealed public class with `[MemoryDiagnoser]`, using public APIs only. The exceptions time what
is internal: `ShapeDrawingBenchmarks`, which `Carbon.Desktop.VectorArt` lets see its painters and baker, and
`ChunkBakeBenchmarks` and `HouseSurveyBenchmarks`, which `Carbon.Desktop.Rendering` lets see its bakers and survey.
