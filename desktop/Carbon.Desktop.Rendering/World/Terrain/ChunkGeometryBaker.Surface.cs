// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using static Carbon.Desktop.Rendering.World.Terrain.ChunkTerrainRenderer;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <content>
/// Ground baking: gradient tiles whose corner colours blend the biomes that meet there, crisp land/water
/// edges with 45 degree corner cuts, and the biome blueprints' ground decals.
/// </content>
internal sealed partial class ChunkGeometryBaker
{
    private readonly ChunkGroundSampler _ground = new();
    private readonly ShorelineBaker _shore;

    /// <summary>Initializes a new instance of the <see cref="ChunkGeometryBaker"/> class.</summary>
    public ChunkGeometryBaker() => _shore = new ShorelineBaker(_ground);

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
        _ripples.Clear();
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
        if (allSolidCavern)
        {
            foreach (MapTile t in _ground.Tiles)
            {
                if (t.Biome != BiomeKind.Cavern || !t.IsSolid)
                {
                    allSolidCavern = false;
                    break;
                }
            }
        }

        if (allSolidCavern)
        {
            float chunkSpan = Chunk2D.Size * tileSize;
            builder.AddRectangle(new RectangleF(cMinX, cMinY, chunkSpan, chunkSpan), new ColorRgba(8, 10, 15, 255));
            return;
        }

        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            float tileWorldY = cMinY + (ly * tileSize);
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                float tileWorldX = cMinX + (lx * tileSize);
                ref readonly MapTile tile = ref chunk.GetTile(lx, ly);
                int wtx = (chunk.ChunkX * Chunk2D.Size) + lx;
                int wty = (chunk.ChunkY * Chunk2D.Size) + ly;

                // Ground: a colour per corner (blended with the neighbours). The centre is the corners' average, the
                // bilinear value there, so no tile shows a diamond; per-tile variety comes from the decals.
                Vector3 nw = _ground.CornerGround(lx, ly, in tile, art);
                Vector3 ne = _ground.CornerGround(lx + 1, ly, in tile, art);
                Vector3 se = _ground.CornerGround(lx + 1, ly + 1, in tile, art);
                Vector3 sw = _ground.CornerGround(lx, ly + 1, in tile, art);

                builder.AddGradientRectangle(
                    new RectangleF(tileWorldX, tileWorldY, tileSize, tileSize),
                    TerrainSurface.ToColor(nw),
                    TerrainSurface.ToColor(ne),
                    TerrainSurface.ToColor(se),
                    TerrainSurface.ToColor(sw),
                    TerrainSurface.ToColor((nw + ne + se + sw) * 0.25f));

                // Every uncovered water tile on the shoreline gets lapping foam; about one open-water tile in ten gets a ripple.
                if (TerrainSurface.IsWater(tile.Biome) &&
                    (!world.Buildings.TryGetStructure(wtx, wty, out StructureTile covering) || !covering.IsOccupied))
                {
                    int rippleSeed = (wtx * 92837111) ^ (wty * 689287499);
                    Vector2 toShore = _shore.ToShore(lx, ly);
                    if (toShore != Vector2.Zero)
                    {
                        _ripples.Add(new RippleSpot(
                            new Vector2(tileWorldX + (tileSize * 0.5f), tileWorldY + (tileSize * 0.5f)),
                            rippleSeed,
                            tile.Biome == BiomeKind.DeepOcean,
                            toShore));
                    }
                    else if (((uint)rippleSeed % 100u) < 11u)
                    {
                        _ripples.Add(new RippleSpot(
                            new Vector2(tileWorldX + (tileSize * 0.5f), tileWorldY + (tileSize * 0.5f)),
                            rippleSeed,
                            tile.Biome == BiomeKind.DeepOcean));
                    }
                }

                // 45 degree cuts where land meets water in a staircase
                _shore.BakeCuts(builder, lx, ly, tileWorldX, tileWorldY, in tile, tileSize, art);

                // Ground details (blueprint decals), under cliff faces and structures
                if (!tile.IsSolid && art is not null && art.TryGetBiome((byte)tile.Biome, out CompiledBiomeArt? biomeArt))
                {
                    bool nearWater = _shore.IsNearWater(lx, ly, in tile);
                    BakeTileMicroDetails(builder, biomeArt, wtx, wty, tileWorldX, tileWorldY, tileSize);
                    TerrainSurface.BakeDecals(builder, biomeArt, wtx, wty, tileWorldX, tileWorldY, tileSize, nearWater);
                }

                if (tile.Biome == BiomeKind.Cavern && tile.IsSolid)
                {
                    builder.AddRectangle(new RectangleF(tileWorldX, tileWorldY, tileSize, tileSize), new ColorRgba(8, 10, 15, 165));
                }

                // 2.5D Cliff Drop Faces & Drop Shadows, and the contact shade at the foot of a cliff to the north
                this.BakeTileCliffFoot(builder, lx, ly, tileWorldX, tileWorldY, in tile, tileSize);
                this.BakeTileCliffFaces(builder, lx, ly, wtx, wty, tileWorldX, tileWorldY, in tile, tileSize, art);

                // Foam and spray at the foot of waterfalls
                this.BakeTileWaterfallSplash(builder, lx, ly, wtx, wty, tileWorldX, tileWorldY, in tile, tileSize);
            }
        }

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
                BakeTileFloors(builder, wtx, wty, tileWorldX, tileWorldY, world, tileSize);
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
                BakeTileStructures(builder, wtx, wty, tileWorldX, tileWorldY, world, tileSize, art);
            }
        }
    }

    private ref readonly MapTile BakeTile(int lx, int ly) => ref _ground.Tile(lx, ly);

    // The cliff code shades the ground it uncovers with the same corner colours.
    private ColorRgba CornerColor(int cx, int cy, in MapTile self, IVectorArtLibrary? art) => _ground.CornerColor(cx, cy, in self, art);

    // The blueprint's fixed micro details (one stamp at the drawn position on some tiles).
    private static void BakeTileMicroDetails(
        ChunkMeshBuilder builder, CompiledBiomeArt biomeArt, int wtx, int wty, float x, float y, float tileSize)
    {
        if (biomeArt.DetailVariants.Length == 0)
        {
            return;
        }

        uint hash = (uint)((wtx * 374761393) ^ (wty * 668265263));
        if ((hash % 100u) < (uint)biomeArt.DetailChancePercent)
        {
            int variantIdx = (int)((hash >> 8) % (uint)biomeArt.DetailVariants.Length);
            bool mirrorX = ((hash >> 16) & 1u) != 0;
            VectorMeshBaker.StampTileShapes(builder, biomeArt.DetailVariants[variantIdx], x, y, tileSize, mirrorX);
        }
    }
}
