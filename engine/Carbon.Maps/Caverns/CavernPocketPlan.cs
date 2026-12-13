// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Collections.Generic;
using Carbon.Maps.Biomes;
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
        bool hasGrandHall,
        (int TileX, int TileY) grandHallBossTile,
        (int TileX, int TileY) grandHallChestTile)
    {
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
        this.HasGrandHall = hasGrandHall;
        this.GrandHallBossTile = grandHallBossTile;
        this.GrandHallChestTile = grandHallChestTile;
    }

    public bool HasGrandHall { get; }

    public (int TileX, int TileY) GrandHallBossTile { get; }

    public (int TileX, int TileY) GrandHallChestTile { get; }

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
        bool isSolid = (packed & 0x80) != 0;
        byte height = (byte)(packed & 0x03);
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
            chunk.AddProp(_props[i]);
        }
    }

    public static CavernPocketPlan Build(ulong seed, in CaveEntranceSite site, float tileSize)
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

        bool[] walkable = ArrayPool<bool>.Shared.Rent(TileCount);
        byte[] chamberKindAt = ArrayPool<byte>.Shared.Rent(TileCount);
        byte[] heightLevels = ArrayPool<byte>.Shared.Rent(TileCount);
        try
        {
            Array.Clear(walkable, 0, TileCount);
            Array.Clear(chamberKindAt, 0, TileCount);
            Array.Clear(heightLevels, 0, TileCount);

            CavernTopologyCarver.Carve(
                seed,
                pocketSeed,
                in site,
                floorNoise,
                walkable,
                heightLevels,
                chamberKindAt,
                packedState,
                variants,
                moistureStripes,
                MoistureStripeLength,
                out bool hasGrandHall,
                out (int TileX, int TileY) grandHallBossTile,
                out (int TileX, int TileY) grandHallChestTile);

            List<CavernPropEntry> rawProps = new(192);
            CavernPropPopulator.Populate(
                seed,
                pocketSeed,
                in site,
                walkable,
                heightLevels,
                chamberKindAt,
                floorNoise,
                tileSize,
                rawProps,
                hasGrandHall,
                grandHallBossTile,
                grandHallChestTile);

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
                hasGrandHall,
                grandHallBossTile,
                grandHallChestTile);
        }
        finally
        {
            ArrayPool<bool>.Shared.Return(walkable);
            ArrayPool<byte>.Shared.Return(chamberKindAt);
            ArrayPool<byte>.Shared.Return(heightLevels);
        }
    }
}
