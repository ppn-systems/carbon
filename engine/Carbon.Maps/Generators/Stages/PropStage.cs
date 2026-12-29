// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Balloons;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Noise;
using Carbon.Maps.Props;

namespace Carbon.Maps.Generators.Stages;

/// <summary>
/// Natural props (trees, ores, bushes, shrines) from the biome prop tables, driven by coherent foliage and
/// mineral-vein density fields. Landmark footprints stay clear.
/// </summary>
public sealed class PropStage : IChunkStage
{
    // The chunk and one tile around it.
    private const int HeightsSide = Chunk2D.Size + 2;

    // No terrain height level: those are 0 to 2.
    private const byte UnknownHeight = byte.MaxValue;

    private readonly ulong _seed;
    private readonly FractalNoise2D _foliage;
    private readonly FractalNoise2D _minerals;
    private readonly PointOfInterestResolver _landmarks;
    private readonly ElevationStage? _terrain;
    private readonly CaveEntranceResolver? _caves;
    private readonly WildBalloonResolver? _balloons;
    private readonly OutpostResolver? _outposts;
    private readonly IReadOnlyList<PlaceSites> _places;

    /// <summary>Initializes a new instance of the <see cref="PropStage"/> class.</summary>
    /// <param name="seed">World seed.</param>
    /// <param name="landmarks">Landmark resolver, whose footprints stay clear of props.</param>
    /// <param name="terrain">Optional terrain elevation stage for cross-chunk cliff edge checks.</param>
    /// <param name="caves">Optional cave entrance resolver whose mouths stay clear of props.</param>
    /// <param name="balloons">Optional resolver of moored balloons, whose camps stay clear of props.</param>
    /// <param name="outposts">Optional resolver of outposts, whose ground stays clear of props.</param>
    /// <param name="places">Optional lone places, whose ground stays clear of props.</param>
    public PropStage(
        ulong seed,
        PointOfInterestResolver landmarks,
        ElevationStage? terrain = null,
        CaveEntranceResolver? caves = null,
        WildBalloonResolver? balloons = null,
        OutpostResolver? outposts = null,
        IReadOnlyList<PlaceSites>? places = null)
    {
        _seed = seed;
        _landmarks = landmarks ?? throw new ArgumentNullException(nameof(landmarks));
        _terrain = terrain;
        _caves = caves;
        _balloons = balloons;
        _outposts = outposts;
        _places = places ?? [];
        _foliage = new FractalNoise2D(seed ^ 0xFEEDFACECAFEBEEFUL);
        _minerals = new FractalNoise2D(seed ^ 0xDEADBEEF1337CAFEUL);
    }

    /// <inheritdoc/>
    public void Populate(Chunk2D chunk, ChunkContext context)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        ReadOnlySpan<TileSample> tiles = context.Tiles;
        CaveEntranceSite cellSite = default;
        bool chunkNearCave = false;
        if (_caves is not null)
        {
            (int cellX, int cellY) = CaveEntranceResolver.CellOfChunk(context.ChunkX, context.ChunkY);
            cellSite = _caves.GetCell(cellX, cellY);
            if (cellSite.Exists)
            {
                int chunkMinX = context.ChunkX * Chunk2D.Size;
                int chunkMinY = context.ChunkY * Chunk2D.Size;
                int chunkMaxX = chunkMinX + Chunk2D.Size - 1;
                int chunkMaxY = chunkMinY + Chunk2D.Size - 1;
                chunkNearCave = cellSite.TileX >= chunkMinX - 4 && cellSite.TileX <= chunkMaxX + 4 &&
                                cellSite.TileY >= chunkMinY - 4 && cellSite.TileY <= chunkMaxY + 4;
            }
        }

        WildBalloonSite camp = this.CampNear(context);
        OutpostSite outpost = this.OutpostNear(context);
        List<(PlaceSites Sites, PlaceSite Site)>? places = this.PlacesNear(context);

        // Up to three tiles of the border ask for the same tile beyond it, and to sample its height is most of making it.
        Span<byte> heightsBeyond = stackalloc byte[HeightsSide * HeightsSide];
        heightsBeyond.Fill(UnknownHeight);
        for (int i = 0; i < tiles.Length; i++)
        {
            ref readonly TileSample s = ref tiles[i];
            int lx = i % Chunk2D.Size;
            int ly = i / Chunk2D.Size;

            // Settlement footprints, cave mouths, balloon camps, outposts and lone places stay clear.
            if (_landmarks.TryGetAt(s.WorldX, s.WorldY, out _) ||
                WildBalloonResolver.InCamp(in camp, s.WorldX, s.WorldY) ||
                OutpostResolver.InSite(in outpost, s.WorldX, s.WorldY) ||
                IsPlaceGround(places, s.WorldX, s.WorldY) ||
                (chunkNearCave &&
                 (((long)(s.WorldX - cellSite.TileX) * (s.WorldX - cellSite.TileX)) +
                  ((long)(s.WorldY - cellSite.TileY) * (s.WorldY - cellSite.TileY)) <= 16L)))
            {
                continue;
            }

            // 1-tile 8-neighbor clearance buffer along cliff transitions (spanning chunk borders cleanly).
            if (this.HasAdjacentCliffTransition(tiles, heightsBeyond, lx, ly, s.WorldX, s.WorldY, s.Tile.HeightLevel))
            {
                continue;
            }

            float foliage = _foliage.Evaluate(s.WorldX * 0.015f, s.WorldY * 0.015f, octaves: 3);
            float minerals = _minerals.Evaluate(s.WorldX * 0.008f, s.WorldY * 0.008f, octaves: 2);
            byte zoneTier = WorldProgression.GetZoneTier(_seed, s.WorldX, s.WorldY);
            if (BiomePropResolver.TryResolveProp(
                s.WorldX,
                s.WorldY,
                lx,
                ly,
                s.Tile.Biome,
                s.Tile.Elevation,
                foliage,
                minerals,
                s.IsNearWater,
                context.TileSize,
                _seed,
                keepClear: false,
                zoneTier,
                out MapProp prop))
            {
                chunk.Props.Add(prop);
            }
        }
    }

    // Asked once a chunk. A camp lies well inside its cell, so only the chunk's own cell can reach the chunk.
    private WildBalloonSite CampNear(ChunkContext context)
    {
        if (_balloons is null)
        {
            return default;
        }

        int minX = context.ChunkX * Chunk2D.Size;
        int minY = context.ChunkY * Chunk2D.Size;
        (int cellX, int cellY) = WildBalloonResolver.CellOfTile(minX, minY);
        return WildBalloonResolver.CouldStandNear(
            cellX, cellY, minX, minY, minX + Chunk2D.Size - 1, minY + Chunk2D.Size - 1, WildBalloonResolver.CampReach)
                ? _balloons.GetCell(cellX, cellY)
                : default;
    }

    // As the camp: an outpost lies well inside its cell.
    private OutpostSite OutpostNear(ChunkContext context)
    {
        if (_outposts is null)
        {
            return default;
        }

        int minX = context.ChunkX * Chunk2D.Size;
        int minY = context.ChunkY * Chunk2D.Size;
        (int cellX, int cellY) = OutpostResolver.CellOfTile(minX, minY);
        return OutpostResolver.CouldStandNear(
            cellX, cellY, minX, minY, minX + Chunk2D.Size - 1, minY + Chunk2D.Size - 1, OutpostLayouts.MaxReach)
                ? _outposts.GetCell(cellX, cellY)
                : default;
    }

    // As the camp. Most chunks have no place near, and then nothing is made.
    private List<(PlaceSites Sites, PlaceSite Site)>? PlacesNear(ChunkContext context)
    {
        List<(PlaceSites, PlaceSite)>? near = null;
        int minX = context.ChunkX * Chunk2D.Size;
        int minY = context.ChunkY * Chunk2D.Size;
        for (int i = 0; i < _places.Count; i++)
        {
            PlaceSites sites = _places[i];
            (int cellX, int cellY) = sites.CellOfTile(minX, minY);
            if (sites.CouldStandNear(cellX, cellY, minX, minY, minX + Chunk2D.Size - 1, minY + Chunk2D.Size - 1, sites.Reach + 2) &&
                sites.GetCell(cellX, cellY) is { Exists: true } site)
            {
                (near ??= []).Add((sites, site));
            }
        }

        return near;
    }

    private static bool IsPlaceGround(List<(PlaceSites Sites, PlaceSite Site)>? places, int tileX, int tileY)
    {
        if (places is not null)
        {
            foreach ((PlaceSites sites, PlaceSite site) in places)
            {
                if (sites.Covers(in site, tileX, tileY))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool HasAdjacentCliffTransition(
        ReadOnlySpan<TileSample> tiles,
        Span<byte> heightsBeyond,
        int lx,
        int ly,
        int worldX,
        int worldY,
        byte centerHeight)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            int ny = ly + dy;
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                int nx = lx + dx;
                byte neighborHeight;
                if ((uint)nx < Chunk2D.Size && (uint)ny < Chunk2D.Size)
                {
                    neighborHeight = tiles[(ny * Chunk2D.Size) + nx].Tile.HeightLevel;
                }
                else if (_terrain is not null)
                {
                    ref byte known = ref heightsBeyond[((ny + 1) * HeightsSide) + nx + 1];
                    if (known == UnknownHeight)
                    {
                        known = _terrain.SampleTerrainHeightLevel(worldX + dx, worldY + dy);
                    }

                    neighborHeight = known;
                }
                else
                {
                    continue;
                }

                if (neighborHeight != centerHeight)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
