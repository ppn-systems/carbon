// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.World.Structures.Bakers;
using Carbon.App.Rendering.World.Terrain.Drifts;
using Carbon.App.Rendering.World.Terrain.Marks;
using Carbon.App.Rendering.World.Terrain.Seams;
using Carbon.App.Rendering.World.Terrain.Shores;
using Carbon.App.Rendering.World.Terrain.Shores.Edges;
using Carbon.App.Rendering.World.Terrain.Underground;
using Carbon.App.Rendering.World.Underground;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Biomes;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Rendering;
using Carbon.Contracts.Maps.Building;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Generators;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using static Carbon.App.Rendering.World.Terrain.ChunkTerrainRenderer;

namespace Carbon.App.Rendering.World.Terrain.Baking;

/// <summary>
/// Bakes the static geometry of one terrain chunk into a <see cref="ChunkMeshBuilder"/>: the gradient tiles of every
/// biome, then the borders between land biomes and the shore, then the decals, cliffs and splashes on top of both, and
/// last the structures, in the mesh's raised layer: the ground of every chunk is drawn before what stands on any. Pure
/// CPU work with no GPU calls, so it runs headless in tests. Owns its scratch buffers, so two renderers never share
/// bake state (audit TS-11). Not thread-safe: one bake at a time per instance.
/// </summary>
internal sealed class ChunkGeometryBaker : CliffBaker.ISurroundings
{
    private const int CavernBorder = 2;

    // Tiles of lava painted ahead in a call even when the frame's time is spent, so that every chunk gets its turn.
    private const int LeastPrepared = 8;

    // The part of something standing that lies open to the sky like a table top.
    private const float TopShare = 0.3f;

    // The tiles of the chunk being baked that lie beside something that leaves traces.
    private readonly bool[] _traced = new bool[Chunk2D.Size * Chunk2D.Size];

    private readonly ChunkGroundSampler _ground = new();

    // What the sky does to each tile of the chunk being baked.
    private readonly ChunkSky _sky = new();
    private readonly ShoreEdgeFinder _finder;
    private readonly ShoreBaker _shore;
    private readonly SeamBaker _seams;
    private readonly PavingDriftBaker _drifts;
    private readonly CliffBaker _cliffs;
    private readonly UndergroundBaker _underground;

    // Whether the chunk being baked lies under the ground, where rock stands as walls and the floor is painted by place.
    private bool _isUnderground;
    private bool _isDeep;

    // Waterfall edges and shore spots found while baking the current chunk.
    private readonly List<WaterfallEdge> _waterfalls = new();
    private readonly List<ShoreSpot> _shoreSpots = new();

    /// <summary>Gets or sets whether seams get patches and plants, and work leaves traces (not on the Low preset).</summary>
    public bool DrawsSeamDetail { get; set; } = true;

    /// <summary>Initializes a new instance of the <see cref="ChunkGeometryBaker"/> class.</summary>
    public ChunkGeometryBaker()
    {
        _finder = new ShoreEdgeFinder(_ground);
        _shore = new ShoreBaker(_ground, _finder);
        _seams = new SeamBaker(_ground);
        _drifts = new PavingDriftBaker(_ground);
        _cliffs = new CliffBaker(this, _waterfalls);
        _underground = new UndergroundBaker(_ground);
    }

    /// <summary>Gets the waterfall edges found by the last <see cref="Bake"/>.</summary>
    public IReadOnlyList<WaterfallEdge> Waterfalls => _waterfalls;

    /// <summary>Gets the shore spots found by the last <see cref="Bake"/>.</summary>
    public IReadOnlyList<ShoreSpot> ShoreSpots => _shoreSpots;

    ref readonly MapTile CliffBaker.ISurroundings.TileAt(int lx, int ly) => ref this.BakeTile(lx, ly);

    ColorRgba CliffBaker.ISurroundings.CornerColorAt(int cx, int cy, in MapTile tile, IVectorArtLibrary? art) => this.CornerColor(cx, cy, in tile, art);

    /// <summary>Gets whether the last <see cref="Bake"/> drew a piece wider than most (<see cref="ChunkRange"/>).</summary>
    public bool HoldsWidePiece { get; private set; }

    // The chunk whose lava is being painted ahead, and the next of its tiles.
    private long _preparing;
    private int _prepared;

    /// <summary>
    /// Paints ahead the lava of a chunk that can wait for its bake, a few tiles at a call, so that no frame pays for all of
    /// it at once; gives true when the chunk is ready to be baked. A chunk without lava is ready at once.
    /// </summary>
    /// <param name="chunk">The chunk.</param>
    /// <param name="world">The streaming world.</param>
    /// <param name="hasTime">Whether the frame has time for more; some tiles are painted whatever it says.</param>
    public bool Prepare(Chunk2D chunk, ChunkWorld2D world, Func<bool> hasTime)
    {
        if (world.Generator is not UnderworldWorldGenerator)
        {
            return true;
        }

        long key = Chunk2D.PackKey(chunk.ChunkX, chunk.ChunkY);
        if (key != _preparing)
        {
            _preparing = key;
            _prepared = 0;
        }

        _ground.Fill(chunk, world);
        int painted = 0;
        for (; _prepared < Chunk2D.Size * Chunk2D.Size; _prepared++)
        {
            if (painted >= LeastPrepared && !hasTime())
            {
                return false;
            }

            int lx = _prepared % Chunk2D.Size;
            int ly = _prepared / Chunk2D.Size;
            if (_underground.PrepareLava(world, lx, ly, (chunk.ChunkX * Chunk2D.Size) + lx, (chunk.ChunkY * Chunk2D.Size) + ly))
            {
                painted++;
            }
        }

        // A later change of this chunk is looked through from the start.
        _prepared = 0;
        return true;
    }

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
        this.HoldsWidePiece = false;
        float tileSize = world.TileSize;
        chunk.GetBounds(tileSize, out float cMinX, out float cMinY, out _, out _);
        _ground.Fill(chunk, world);

        bool allSolidCavern = !world.Buildings.HasStructuresInChunk(chunk.ChunkX, chunk.ChunkY) && this.IsAllRock();

        if (allSolidCavern)
        {
            float chunkSpan = Chunk2D.Size * tileSize;
            builder.AddRectangle(new RectangleF(cMinX, cMinY, chunkSpan, chunkSpan), new ColorRgba(8, 10, 15, 255));
            return;
        }

        int baseX = chunk.ChunkX * Chunk2D.Size;
        int baseY = chunk.ChunkY * Chunk2D.Size;
        _isUnderground = UndergroundPlaces.IsUnderground(world.Generator);
        _isDeep = world.Generator is UnderworldWorldGenerator;
        if (_isUnderground)
        {
            _underground.Begin(chunk, world);
        }

        _sky.Ask(chunk, world);
        _shore.Find(baseX, baseY, tileSize, art);
        _seams.Find(baseX, baseY, tileSize, art);
        this.BakeGround(builder, chunk, world, art, cMinX, cMinY, tileSize);
        this.BakeSeamsAndShore(builder, chunk, world, art, cMinX, cMinY, tileSize);
        this.BakeOnGround(builder, chunk, art, cMinX, cMinY, tileSize);

        // Building Structures (Floors first, then Walls, Doors, Furniture & Roof Interior Shading) in two passes
        // so multi-tile furniture (e.g. 2x1 market stalls, beds) is never overwritten by the next tile's FloorBeneath.
        TraceBaker.Find(world, baseX, baseY, Chunk2D.Size, this.DrawsSeamDetail ? art : null, _traced);
        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            float tileWorldY = cMinY + (ly * tileSize);
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                float tileWorldX = cMinX + (lx * tileSize);
                int wtx = (chunk.ChunkX * Chunk2D.Size) + lx;
                int wty = (chunk.ChunkY * Chunk2D.Size) + ly;
                int first = builder.VertexCount;
                if (StructureTileBaker.BakeFloors(builder, wtx, wty, tileWorldX, tileWorldY, world, tileSize) == StructureKind.StoneFloor)
                {
                    _drifts.Bake(builder, world, lx, ly, new Vector2(tileWorldX, tileWorldY), (wtx, wty), art);
                }

                if (_traced[(ly * Chunk2D.Size) + lx])
                {
                    TraceBaker.Bake(builder, wtx, wty, tileWorldX, tileWorldY, world, tileSize, art);
                }

                builder.LiftToBand(first, (int)SkyReachRule.Floor(_sky[lx, ly]));
            }
        }

        // What stands may reach into the next chunk, so it lies apart from the ground (ChunkTerrainRenderer.Render).
        builder.StartRaised();
        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            float tileWorldY = cMinY + (ly * tileSize);
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                float tileWorldX = cMinX + (lx * tileSize);
                int wtx = (chunk.ChunkX * Chunk2D.Size) + lx;
                int wty = (chunk.ChunkY * Chunk2D.Size) + ly;
                if (HiddenChambers.Hides(world, wtx, wty))
                {
                    continue;
                }

                int first = builder.VertexCount;
                StructureTileBaker.BakeStructures(builder, wtx, wty, tileWorldX, tileWorldY, world, tileSize, art);
                this.HoldsWidePiece |= IsWide(world, wtx, wty, art);
                this.MarkStanding(builder, first, world, wtx, wty, _sky[lx, ly]);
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
                if (!BiomeLand.IsUnderground(tile.Biome) || !tile.IsSolid)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool IsWide(ChunkWorld2D world, int wtx, int wty, IVectorArtLibrary? art) =>
        art is not null && world.Buildings.TryGetStructure(wtx, wty, out StructureTile stands) &&
        art.TryGetStructure((byte)stands.Type, out CompiledStructureArt? drawn) &&
        Math.Max(drawn.FootprintWidth, drawn.FootprintHeight) - 1 > ChunkRange.UsualOverhangTiles;

    // What stands is upright, so snow lies only on its top; on a wall or a door front not at all.
    private void MarkStanding(ChunkMeshBuilder builder, int first, ChunkWorld2D world, int wtx, int wty, SkyReach reach)
    {
        if (!world.Buildings.TryGetStructure(wtx, wty, out StructureTile stands) || stands.Category == StructureCategory.Floor)
        {
            builder.LiftToBand(first, (int)reach);
        }
        else if (stands.Category is StructureCategory.Wall or StructureCategory.Door or StructureCategory.Pillar)
        {
            builder.LiftToBand(first, (int)SkyReachRule.Upright(reach));
        }
        else
        {
            SkyReach top = reach == SkyReach.Snows ? SkyReach.Tops : reach;
            builder.LiftTop(first, (int)top, (int)SkyReachRule.Upright(reach), TopShare);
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
                if (this.IsCarved(in tile))
                {
                    int painted = builder.VertexCount;
                    _underground.Bake(builder, lx, ly, (chunk.ChunkX * Chunk2D.Size) + lx, (chunk.ChunkY * Chunk2D.Size) + ly);
                    builder.LiftToBand(painted, (int)_sky[lx, ly]);
                    continue;
                }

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
                builder.LiftToBand(first, (int)_sky[lx, ly]);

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
        ChunkMeshBuilder builder, Chunk2D chunk, ChunkWorld2D world, IVectorArtLibrary? art, float cMinX, float cMinY, float tileSize)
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

                // The shore a water tile draws is its bank's land; the shader leaves the water itself alone.
                SkyReach reach = WaterWading.IsWater(chunk.GetTile(lx, ly).Biome) && builder.VertexCount > first
                    ? SkyReachRule.Bank(world, (chunk.ChunkX * Chunk2D.Size) + lx, (chunk.ChunkY * Chunk2D.Size) + ly)
                    : _sky[lx, ly];
                builder.LiftToBand(first, (int)reach);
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
                // The tile as drawn: floor behind a cracked wall is rock until the wall is down.
                ref readonly MapTile tile = ref _ground.Tile(lx, ly);
                int wtx = (chunk.ChunkX * Chunk2D.Size) + lx;
                int wty = (chunk.ChunkY * Chunk2D.Size) + ly;
                SkyReach reach = _sky[lx, ly];
                int first = builder.VertexCount;

                bool painted = this.IsCarved(in tile);
                BiomeKind marked = tile.Biome;
                if (_ground.Deep is { } lands && DeepGround.IsLand(marked))
                {
                    marked = lands.Mixed(wtx, wty);
                    if (!tile.IsSolid)
                    {
                        DeepFloorPainter.Paint(new TileCanvas(builder, wtx, wty, tileSize), lands, marked);
                    }
                }

                if (!painted && !tile.IsSolid && art is not null && art.TryGetBiome((byte)marked, out CompiledBiomeArt? biomeArt))
                {
                    bool nearWater = _finder.IsNearWater(lx, ly, in tile);
                    BakeTileMicroDetails(builder, biomeArt, wtx, wty, tileWorldX, tileWorldY, tileSize);
                    TerrainSurface.BakeDecals(builder, biomeArt, wtx, wty, tileWorldX, tileWorldY, tileSize, nearWater);
                }

                if (_isDeep && !painted && !tile.IsSolid)
                {
                    _underground.BakeLavaShore(builder, lx, ly, wtx, wty);
                }

                // 2.5D cliff faces and drop shadows, the contact shade at the foot of a cliff to the north, waterfall foam.
                // Under the ground a wall paints its own foot and shade; only the ledges of a terrace are left to draw.
                bool isRock = painted && tile.IsSolid;
                bool underWall = painted && CavernRock.IsRock(in _ground.Tile(lx, ly - 1));
                if (!isRock && !underWall)
                {
                    _cliffs.BakeFoot(builder, lx, ly, wtx, wty, tileWorldX, tileWorldY, in tile, tileSize, art);
                }

                builder.LiftToBand(first, (int)reach);
                first = builder.VertexCount;
                if (!isRock)
                {
                    _cliffs.BakeFaces(builder, lx, ly, wtx, wty, tileWorldX, tileWorldY, in tile, tileSize, art);
                }

                builder.LiftToBand(first, (int)SkyReachRule.Upright(reach));
                first = builder.VertexCount;
                _cliffs.BakeSplash(builder, lx, ly, wtx, wty, tileWorldX, tileWorldY, in tile, tileSize);
                builder.LiftToBand(first, (int)reach);
            }
        }
    }

    // What the painter of the underground draws whole: every tile of a mine, and only rock and lava in the underworld,
    // whose floor and water are ground like any other.
    private bool IsCarved(in MapTile tile) =>
        _isUnderground && BiomeLand.IsUnderground(tile.Biome) && (!_isDeep || tile.IsSolid);

    private ref readonly MapTile BakeTile(int lx, int ly) => ref _ground.Tile(lx, ly);

    // The cliff code shades the ground it uncovers with the same corner colours.
    private ColorRgba CornerColor(int cx, int cy, in MapTile self, IVectorArtLibrary? art) => _ground.CornerColor(cx, cy, in self, art);

    // The blueprint's micro details, grown in patches.
    private static void BakeTileMicroDetails(
        ChunkMeshBuilder builder, CompiledBiomeArt biomeArt, int wtx, int wty, float x, float y, float tileSize)
    {
        if (GroundMarks.TryGet(wtx, wty, biomeArt.Details.Variants.Length, biomeArt.Details.ChancePercent, out GroundMark mark))
        {
            CompiledVectorShape[] shapes = biomeArt.Details.Variants[mark.Variant];
            Vector2 drift = GroundMarks.Drift(shapes, in mark) * (tileSize / 32f);
            VectorMeshBaker.StampTileShapes(builder, shapes, x + drift.X, y + drift.Y, tileSize, mark.Mirrored);
        }
    }
}
