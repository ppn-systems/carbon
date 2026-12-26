// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.Rendering.World.Terrain.Seams;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using static Carbon.Desktop.Rendering.World.Terrain.ChunkTerrainRenderer;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// Bakes the static geometry of one terrain chunk into a <see cref="ChunkMeshBuilder"/>: the gradient tiles of every
/// biome, then the borders between land biomes and the shore, then the decals, cliffs and splashes on top of both, and
/// last the structures. Pure CPU work with no GPU calls, so it runs headless in tests. Owns its scratch buffers, so two
/// renderers never share bake state (audit TS-11). Not thread-safe: one bake at a time per instance.
/// </summary>
internal sealed class ChunkGeometryBaker : CliffBaker.ISurroundings
{
    private const int CavernBorder = 2;

    // The part of something standing that lies open to the sky like a table top.
    private const float TopShare = 0.3f;

    private readonly ChunkGroundSampler _ground = new();

    // What the sky does to each tile of the chunk being baked.
    private readonly SkyReach[] _reach = new SkyReach[Chunk2D.Size * Chunk2D.Size];
    private readonly ShoreEdgeFinder _finder;
    private readonly ShoreBaker _shore;
    private readonly SeamBaker _seams;
    private readonly CliffBaker _cliffs;

    // Waterfall edges and shore spots found while baking the current chunk.
    private readonly List<WaterfallEdge> _waterfalls = new();
    private readonly List<ShoreSpot> _shoreSpots = new();

    /// <summary>Gets or sets whether seams get patches and plants (not on the Low preset).</summary>
    public bool DrawsSeamDetail { get; set; } = true;

    /// <summary>Initializes a new instance of the <see cref="ChunkGeometryBaker"/> class.</summary>
    public ChunkGeometryBaker()
    {
        _finder = new ShoreEdgeFinder(_ground);
        _shore = new ShoreBaker(_ground, _finder);
        _seams = new SeamBaker(_ground);
        _cliffs = new CliffBaker(this, _waterfalls);
    }

    /// <summary>Gets the waterfall edges found by the last <see cref="Bake"/>.</summary>
    public IReadOnlyList<WaterfallEdge> Waterfalls => _waterfalls;

    /// <summary>Gets the shore spots found by the last <see cref="Bake"/>.</summary>
    public IReadOnlyList<ShoreSpot> ShoreSpots => _shoreSpots;

    ref readonly MapTile CliffBaker.ISurroundings.TileAt(int lx, int ly) => ref this.BakeTile(lx, ly);

    ColorRgba CliffBaker.ISurroundings.CornerColorAt(int cx, int cy, in MapTile tile, IVectorArtLibrary? art) => this.CornerColor(cx, cy, in tile, art);

    /// <summary>
    /// Bakes the complete static geometry of one chunk (ground, decals, cliffs, ramps, and structures) into
    /// <paramref name="builder"/>. Pure CPU work: no GPU calls, so it can be measured headless.
    /// </summary>
    /// <param name="builder">Destination builder (not cleared).</param>
    /// <param name="chunk">The chunk.</param>
    /// <param name="world">The streaming world (neighbour tiles, nav grid, buildings).</param>
    /// <param name="art">Vector art repository (biome blueprints), or <c>null</c> for flat fallbacks.</param>
    public void Bake(ChunkMeshBuilder builder, Chunk2D chunk, ChunkWorld2D world, IVectorArtLibrary? art)
    {
        _waterfalls.Clear();
        _shoreSpots.Clear();
        float tileSize = world.TileSize;
        chunk.GetBounds(tileSize, out float cMinX, out float cMinY, out _, out _);
        _ground.Fill(chunk, world);

        int baseCellX = chunk.ChunkX << 1;
        int baseCellY = chunk.ChunkY << 1;
        bool allSolidCavern =
            !world.Buildings.HasStructuresInCell(baseCellX, baseCellY) &&
            !world.Buildings.HasStructuresInCell(baseCellX + 1, baseCellY) &&
            !world.Buildings.HasStructuresInCell(baseCellX, baseCellY + 1) &&
            !world.Buildings.HasStructuresInCell(baseCellX + 1, baseCellY + 1);
        allSolidCavern = allSolidCavern && this.IsAllRock();

        if (allSolidCavern)
        {
            float chunkSpan = Chunk2D.Size * tileSize;
            builder.AddRectangle(new RectangleF(cMinX, cMinY, chunkSpan, chunkSpan), new ColorRgba(8, 10, 15, 255));
            return;
        }

        int baseX = chunk.ChunkX * Chunk2D.Size;
        int baseY = chunk.ChunkY * Chunk2D.Size;
        this.AskTheSky(chunk, world);
        _shore.Find(baseX, baseY, tileSize, art);
        _seams.Find(baseX, baseY, tileSize, art);
        this.BakeGround(builder, chunk, world, art, cMinX, cMinY, tileSize);
        this.BakeSeamsAndShore(builder, art, cMinX, cMinY, tileSize);
        this.BakeOnGround(builder, chunk, art, cMinX, cMinY, tileSize);

        // Building Structures (Floors first, then Walls, Doors, Furniture & Roof Interior Shading) in two passes
        // so multi-tile furniture (e.g. 2x1 market stalls, beds) is never overwritten by the next tile's FloorBeneath.
        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            float tileWorldY = cMinY + (ly * tileSize);
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                float tileWorldX = cMinX + (lx * tileSize);
                int wtx = (chunk.ChunkX * Chunk2D.Size) + lx;
                int wty = (chunk.ChunkY * Chunk2D.Size) + ly;
                int first = builder.VertexCount;
                StructureTileBaker.BakeFloors(builder, wtx, wty, tileWorldX, tileWorldY, world, tileSize);
                builder.LiftToBand(first, (int)_reach[(ly * Chunk2D.Size) + lx]);
            }
        }

        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            float tileWorldY = cMinY + (ly * tileSize);
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                float tileWorldX = cMinX + (lx * tileSize);
                int wtx = (chunk.ChunkX * Chunk2D.Size) + lx;
                int wty = (chunk.ChunkY * Chunk2D.Size) + ly;
                int first = builder.VertexCount;
                StructureTileBaker.BakeStructures(builder, wtx, wty, tileWorldX, tileWorldY, world, tileSize, art);
                this.MarkStanding(builder, first, world, wtx, wty, _reach[(ly * Chunk2D.Size) + lx]);
            }
        }
    }

    // Whether the chunk and two tiles around it are solid cavern rock: nothing further off shows in it.
    private bool IsAllRock()
    {
        for (int ly = -CavernBorder; ly < Chunk2D.Size + CavernBorder; ly++)
        {
            for (int lx = -CavernBorder; lx < Chunk2D.Size + CavernBorder; lx++)
            {
                ref readonly MapTile tile = ref _ground.Tile(lx, ly);
                if (tile.Biome != BiomeKind.Cavern || !tile.IsSolid)
                {
                    return false;
                }
            }
        }

        return true;
    }

    // What stands is upright, so snow lies only on its top; on a wall or a door front not at all.
    private void MarkStanding(ChunkMeshBuilder builder, int first, ChunkWorld2D world, int wtx, int wty, SkyReach reach)
    {
        if (!world.Buildings.TryGetStructure(wtx, wty, out StructureTile stands) || stands.Category == StructureCategory.Floor)
        {
            builder.LiftToBand(first, (int)reach);
        }
        else if (stands.Category is StructureCategory.Wall or StructureCategory.Door)
        {
            builder.LiftToBand(first, (int)SkyReachRule.Upright(reach));
        }
        else
        {
            builder.LiftTop(first, (int)reach, (int)SkyReachRule.Upright(reach), TopShare);
        }
    }

    private void AskTheSky(Chunk2D chunk, ChunkWorld2D world)
    {
        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                _reach[(ly * Chunk2D.Size) + lx] = SkyReachRule.Of(
                    world, (chunk.ChunkX * Chunk2D.Size) + lx, (chunk.ChunkY * Chunk2D.Size) + ly, in chunk.GetTile(lx, ly));
            }
        }
    }

    // Ground: a colour per corner, blended within a biome. The centre is the corners' average, the bilinear value
    // there, so no tile shows a diamond; per-tile variety comes from the decals.
    // The bake loops are compiled fully on first call: a screen of chunks is baked before tiered JIT would redo them.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void BakeGround(
        ChunkMeshBuilder builder, Chunk2D chunk, ChunkWorld2D world, IVectorArtLibrary? art, float cMinX, float cMinY, float tileSize)
    {
        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            float tileWorldY = cMinY + (ly * tileSize);
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                float tileWorldX = cMinX + (lx * tileSize);
                ref readonly MapTile tile = ref chunk.GetTile(lx, ly);
                Vector3 nw = _ground.CornerGround(lx, ly, in tile, art);
                Vector3 ne = _ground.CornerGround(lx + 1, ly, in tile, art);
                Vector3 se = _ground.CornerGround(lx + 1, ly + 1, in tile, art);
                Vector3 sw = _ground.CornerGround(lx, ly + 1, in tile, art);

                int first = builder.VertexCount;
                builder.AddGradientRectangle(
                    new RectangleF(tileWorldX, tileWorldY, tileSize, tileSize),
                    TerrainSurface.ToColor(nw),
                    TerrainSurface.ToColor(ne),
                    TerrainSurface.ToColor(se),
                    TerrainSurface.ToColor(sw),
                    TerrainSurface.ToColor((nw + ne + se + sw) * 0.25f),
                    WaterWading.IsWater(tile.Biome) ? TerrainShader.WaterGround : TerrainShader.Ground);
                builder.LiftToBand(first, (int)_reach[(ly * Chunk2D.Size) + lx]);

                this.CollectShoreSpots(chunk, world, lx, ly, tileWorldX, tileWorldY, tileSize);
            }
        }
    }

    // Every uncovered shore segment gets lapping foam.
    private void CollectShoreSpots(Chunk2D chunk, ChunkWorld2D world, int lx, int ly, float x, float y, float tileSize)
    {
        int wtx = (chunk.ChunkX * Chunk2D.Size) + lx;
        int wty = (chunk.ChunkY * Chunk2D.Size) + ly;
        if (world.Buildings.TryGetStructure(wtx, wty, out StructureTile covering) && covering.IsOccupied)
        {
            return;
        }

        int seed = (wtx * 92837111) ^ (wty * 689287499);
        Vector2 centre = new(x + (tileSize * 0.5f), y + (tileSize * 0.5f));
        ShoreFoamSpots.Collect(_shoreSpots, _shore.Edges, lx, ly, centre, seed);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void BakeSeamsAndShore(
        ChunkMeshBuilder builder, IVectorArtLibrary? art, float cMinX, float cMinY, float tileSize)
    {
        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            float y = cMinY + (ly * tileSize);
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                float x = cMinX + (lx * tileSize);
                int first = builder.VertexCount;
                _seams.Bake(builder, lx, ly, x, y, tileSize, art, this.DrawsSeamDetail, _shore.IsCut(lx, ly));
                _shore.Bake(builder, lx, ly, x, y, tileSize, art);
                builder.LiftToBand(first, (int)_reach[(ly * Chunk2D.Size) + lx]);
            }
        }
    }

    // Decals, cliff faces and their shade, and the foam at the foot of waterfalls: under the structures.
    private void BakeOnGround(
        ChunkMeshBuilder builder, Chunk2D chunk, IVectorArtLibrary? art, float cMinX, float cMinY, float tileSize)
    {
        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            float tileWorldY = cMinY + (ly * tileSize);
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                float tileWorldX = cMinX + (lx * tileSize);
                ref readonly MapTile tile = ref chunk.GetTile(lx, ly);
                int wtx = (chunk.ChunkX * Chunk2D.Size) + lx;
                int wty = (chunk.ChunkY * Chunk2D.Size) + ly;
                SkyReach reach = _reach[(ly * Chunk2D.Size) + lx];
                int first = builder.VertexCount;

                if (!tile.IsSolid && art is not null && art.TryGetBiome((byte)tile.Biome, out CompiledBiomeArt? biomeArt))
                {
                    bool nearWater = _finder.IsNearWater(lx, ly, in tile);
                    BakeTileMicroDetails(builder, biomeArt, wtx, wty, tileWorldX, tileWorldY, tileSize);
                    TerrainSurface.BakeDecals(builder, biomeArt, wtx, wty, tileWorldX, tileWorldY, tileSize, nearWater);
                }

                if (tile.Biome == BiomeKind.Cavern && tile.IsSolid)
                {
                    builder.AddRectangle(new RectangleF(tileWorldX, tileWorldY, tileSize, tileSize), new ColorRgba(8, 10, 15, 165));
                }

                // 2.5D cliff faces and drop shadows, the contact shade at the foot of a cliff to the north, waterfall foam.
                _cliffs.BakeFoot(builder, lx, ly, wtx, wty, tileWorldX, tileWorldY, in tile, tileSize, art);
                builder.LiftToBand(first, (int)reach);
                first = builder.VertexCount;
                _cliffs.BakeFaces(builder, lx, ly, wtx, wty, tileWorldX, tileWorldY, in tile, tileSize, art);
                builder.LiftToBand(first, (int)SkyReachRule.Upright(reach));
                first = builder.VertexCount;
                _cliffs.BakeSplash(builder, lx, ly, wtx, wty, tileWorldX, tileWorldY, in tile, tileSize);
                builder.LiftToBand(first, (int)reach);
            }
        }
    }

    private ref readonly MapTile BakeTile(int lx, int ly) => ref _ground.Tile(lx, ly);

    // The cliff code shades the ground it uncovers with the same corner colours.
    private ColorRgba CornerColor(int cx, int cy, in MapTile self, IVectorArtLibrary? art) => _ground.CornerColor(cx, cy, in self, art);

    // The blueprint's micro details, grown in patches.
    private static void BakeTileMicroDetails(
        ChunkMeshBuilder builder, CompiledBiomeArt biomeArt, int wtx, int wty, float x, float y, float tileSize)
    {
        if (GroundMarks.TryGet(wtx, wty, biomeArt.DetailVariants.Length, biomeArt.DetailChancePercent, out GroundMark mark))
        {
            CompiledVectorShape[] shapes = biomeArt.DetailVariants[mark.Variant];
            Vector2 drift = GroundMarks.Drift(shapes, in mark) * (tileSize / 32f);
            VectorMeshBaker.StampTileShapes(builder, shapes, x + drift.X, y + drift.Y, tileSize, mark.Mirrored);
        }
    }
}
