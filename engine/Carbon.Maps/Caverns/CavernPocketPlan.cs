// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Caverns.Motherlodes;
using Carbon.Maps.Data;
using Carbon.Maps.Noise;
using Carbon.Maps.Props;
using Carbon.Primitives.Hashing;

namespace Carbon.Maps.Caverns;

/// <summary>
/// Precomputed, 100%-connected multi-chamber subterranean cavern layout around a single <see cref="CaveEntranceSite"/>
/// (ADR-076). Read queries (<see cref="TrySampleTile"/> and <see cref="CopyPropsForChunk"/>) perform zero heap allocations.
/// </summary>
internal sealed class CavernPocketPlan
{
    public const int HalfExtent = 80;
    public const int GridSize = HalfExtent * 2;
    public const int TileCount = GridSize * GridSize;
    private const int MoistureStripeCount = 4;
    private const int MoistureStripeLength = TileCount / MoistureStripeCount;
    private const int SolidBit = 0x80;
    private const int HeightMask = 0x03;

    private readonly CaveEntranceSite _site;
    private readonly byte[] _packedState;
    private readonly byte[] _variants;
    private readonly float[][] _moistureStripes;
    private readonly int _minChunkX;
    private readonly int _minChunkY;
    private readonly int _chunkSpanX;
    private readonly int _chunkSpanY;
    private readonly int[] _chunkOffsets;
    private readonly MapProp[] _props;
    private readonly (int TileX, int TileY)[] _caches;

    private CavernPocketPlan(
        CaveEntranceSite site,
        byte[] packedState,
        byte[] variants,
        float[][] moistureStripes,
        int minChunkX,
        int minChunkY,
        int chunkSpanX,
        int chunkSpanY,
        int[] chunkOffsets,
        MapProp[] props,
        GrandHallSites? hall,
        (int TileX, int TileY)[] caches,
        MotherlodeSite? motherlode)
    {
        this.Motherlode = motherlode;
        _site = site;
        _packedState = packedState;
        _variants = variants;
        _moistureStripes = moistureStripes;
        _minChunkX = minChunkX;
        _minChunkY = minChunkY;
        _chunkSpanX = chunkSpanX;
        _chunkSpanY = chunkSpanY;
        _chunkOffsets = chunkOffsets;
        _props = props;
        this.HasGrandHall = hall.HasValue;
        this.GrandHallBossTile = hall.GetValueOrDefault().BossTile;
        this.GrandHallChestTile = hall.GetValueOrDefault().ChestTile;
        _caches = caches;
    }

    public bool HasGrandHall { get; }

    public (int TileX, int TileY) GrandHallBossTile { get; }

    public (int TileX, int TileY) GrandHallChestTile { get; }

    /// <summary>Gets the world tiles of the miner's caches.</summary>
    public ReadOnlySpan<(int TileX, int TileY)> MinerCaches => _caches;

    /// <summary>Gets the motherlode of the mine, when it has one (ADR-194 D7).</summary>
    public MotherlodeSite? Motherlode { get; }

    public bool OverlapsChunk(int baseTileX, int baseTileY) =>
        baseTileX + Chunk2D.Size > _site.TileX - HalfExtent &&
        baseTileX < _site.TileX + HalfExtent &&
        baseTileY + Chunk2D.Size > _site.TileY - HalfExtent &&
        baseTileY < _site.TileY + HalfExtent;

    public bool TrySampleTile(int worldTileX, int worldTileY, out MapTile tile)
    {
        int lx = worldTileX - _site.TileX + HalfExtent;
        int ly = worldTileY - _site.TileY + HalfExtent;
        if ((uint)lx >= GridSize || (uint)ly >= GridSize)
        {
            tile = default;
            return false;
        }

        int idx = (ly * GridSize) + lx;
        byte packed = _packedState[idx];
        bool isSolid = (packed & SolidBit) != 0;
        byte height = (byte)(packed & HeightMask);
        int stripe = idx / MoistureStripeLength;
        int offset = idx - (stripe * MoistureStripeLength);

        tile = new MapTile(
            BiomeKind.Cavern,
            Elevation: isSolid ? 0.85f : 0.45f + (height * 0.12f),
            Temperature: 0.42f,
            Moisture: _moistureStripes[stripe][offset],
            IsSolid: isSolid,
            Variant: _variants[idx],
            HeightLevel: height);
        return true;
    }

    public void CopyPropsForChunk(Chunk2D chunk, int chunkX, int chunkY)
    {
        int bx = chunkX - _minChunkX;
        int by = chunkY - _minChunkY;
        if ((uint)bx >= (uint)_chunkSpanX || (uint)by >= (uint)_chunkSpanY)
        {
            return;
        }

        int bucket = (by * _chunkSpanX) + bx;
        int start = _chunkOffsets[bucket];
        int end = _chunkOffsets[bucket + 1];
        for (int i = start; i < end; i++)
        {
            chunk.Props.Add(_props[i]);
        }
    }

    public static CavernPocketPlan Build(ulong seed, in CaveEntranceSite site, float tileSize, MineCatalog mines)
    {
        ulong pocketSeed = SpatialHash.Hash(seed ^ 0xC47E9A1D5F0B3E21UL, site.CellX, site.CellY);
        FractalNoise2D floorNoise = new(pocketSeed ^ 0xBF58476D1CE4E5B9UL);

        byte[] packedState = new byte[TileCount];
        byte[] variants = new byte[TileCount];
        float[][] moistureStripes = new float[MoistureStripeCount][];
        for (int i = 0; i < MoistureStripeCount; i++)
        {
            moistureStripes[i] = new float[MoistureStripeLength];
        }

        CavernLayout layout = CavernLayout.Draw(pocketSeed);
        FractalNoise2D wallNoise = new(pocketSeed ^ 0x9E3779B97F4A7C15UL);
        using CavernFloor floor = new();
        CavernCarver.Carve(floor, layout, wallNoise);
        CavernWalls.Finish(floor);
        CavernHeights.Set(floor, floorNoise);
        GrandHallSites? hall = GrandHallSites.TrySelect(layout, floor, in site, out GrandHallSites found) ? found : null;
        BuildTiles(seed, in site, floor, floorNoise, packedState, variants, moistureStripes);

        CavernWays ways = CavernWays.From(floor, (HalfExtent, HalfExtent + 1));
        (int X, int Y)? lode = null;
        MapPropKind ore = MapPropKind.None;
        if (MotherlodeSelector.TrySelect(pocketSeed, layout, floor, in site, mines, ways, out (int X, int Y) at, out ore))
        {
            lode = at;
        }

        (int X, int Y)[] caches = MinerCacheSites.Select(pocketSeed, layout, floor, in site, hall, lode);
        List<CavernPropEntry> rawProps = new(192);
        CavernFurnishing.Furnish(seed, pocketSeed, in site, tileSize, floor, layout, hall, caches, lode, mines, rawProps);
        MotherlodeSite? motherlode = null;
        if (lode is (int X, int Y) mass)
        {
            int worldX = site.TileX + mass.X - HalfExtent;
            int worldY = site.TileY + mass.Y - HalfExtent;
            rawProps.Add(MotherlodeMass.Make(worldX, worldY, ore, tileSize));
            motherlode = new MotherlodeSite(
                worldX, worldY, ore, CavernPropLook.Of(ore).Secondary,
                ToWorld(in site, MotherlodeSurroundings.Seam(floor, ways, mass)),
                ToWorld(in site, MotherlodeSurroundings.MouthsOf(floor, mass)));
        }

        int minChunkX = Chunk2D.ToChunkCoord(site.TileX - HalfExtent);
        int minChunkY = Chunk2D.ToChunkCoord(site.TileY - HalfExtent);
        int maxChunkX = Chunk2D.ToChunkCoord(site.TileX + HalfExtent - 1);
        int maxChunkY = Chunk2D.ToChunkCoord(site.TileY + HalfExtent - 1);
        int chunkSpanX = maxChunkX - minChunkX + 1;
        int chunkSpanY = maxChunkY - minChunkY + 1;
        int bucketCount = chunkSpanX * chunkSpanY;

        int[] chunkOffsets = new int[bucketCount + 1];
        for (int i = 0; i < rawProps.Count; i++)
        {
            CavernPropEntry entry = rawProps[i];
            int bx = entry.ChunkX - minChunkX;
            int by = entry.ChunkY - minChunkY;
            if ((uint)bx < (uint)chunkSpanX && (uint)by < (uint)chunkSpanY)
            {
                chunkOffsets[(by * chunkSpanX) + bx + 1]++;
            }
        }

        for (int i = 1; i <= bucketCount; i++)
        {
            chunkOffsets[i] += chunkOffsets[i - 1];
        }

        MapProp[] bucketedProps = new MapProp[chunkOffsets[bucketCount]];
        Span<int> writeCursors = bucketCount <= 64 ? stackalloc int[bucketCount] : new int[bucketCount];
        for (int i = 0; i < bucketCount; i++)
        {
            writeCursors[i] = chunkOffsets[i];
        }

        for (int i = 0; i < rawProps.Count; i++)
        {
            CavernPropEntry entry = rawProps[i];
            int bx = entry.ChunkX - minChunkX;
            int by = entry.ChunkY - minChunkY;
            if ((uint)bx < (uint)chunkSpanX && (uint)by < (uint)chunkSpanY)
            {
                int b = (by * chunkSpanX) + bx;
                bucketedProps[writeCursors[b]++] = entry.Prop;
            }
        }

        return new CavernPocketPlan(
            site,
            packedState,
            variants,
            moistureStripes,
            minChunkX,
            minChunkY,
            chunkSpanX,
            chunkSpanY,
            chunkOffsets,
            bucketedProps,
            hall,
            ToWorld(in site, caches),
            motherlode);
    }

    private static (int TileX, int TileY)[] ToWorld(in CaveEntranceSite site, (int X, int Y)[] caches)
    {
        (int TileX, int TileY)[] world = new (int TileX, int TileY)[caches.Length];
        for (int i = 0; i < caches.Length; i++)
        {
            world[i] = (site.TileX + caches[i].X - HalfExtent, site.TileY + caches[i].Y - HalfExtent);
        }

        return world;
    }

    private static void BuildTiles(
        ulong seed,
        in CaveEntranceSite site,
        CavernFloor floor,
        FractalNoise2D floorNoise,
        byte[] packedState,
        byte[] variants,
        float[][] moistureStripes)
    {
        for (int y = 0; y < GridSize; y++)
        {
            int wy = site.TileY + (y - HalfExtent);
            for (int x = 0; x < GridSize; x++)
            {
                int wx = site.TileX + (x - HalfExtent);
                int idx = (y * GridSize) + x;
                bool isSolid = !floor.IsWalkable(x, y);
                byte height = floor.HeightAt(x, y);
                float detail = floorNoise.Evaluate(wx * 0.15f, wy * 0.15f, octaves: 2);
                byte variant = CavernTileVariant.Of(seed, wx, wy);

                packedState[idx] = (byte)((isSolid ? SolidBit : 0) | (height & HeightMask));
                variants[idx] = variant;
                int stripe = idx / MoistureStripeLength;
                int offset = idx - (stripe * MoistureStripeLength);
                moistureStripes[stripe][offset] = Math.Clamp(detail, 0.25f, 0.75f);
            }
        }
    }
}
