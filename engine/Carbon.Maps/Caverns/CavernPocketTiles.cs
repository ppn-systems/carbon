// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Noise;

namespace Carbon.Maps.Caverns;

/// <summary>
/// The tiles of a cavern pocket, packed: solid and height, variant and moisture of each place of the grid. Sampling one
/// allocates nothing.
/// </summary>
internal sealed class CavernPocketTiles
{
    private const int MoistureStripeCount = 4;
    private const int MoistureStripeLength = CavernPocketPlan.TileCount / MoistureStripeCount;
    private const int SolidBit = 0x80;
    private const int HeightMask = 0x03;

    private readonly byte[] _packedState = new byte[CavernPocketPlan.TileCount];
    private readonly byte[] _variants = new byte[CavernPocketPlan.TileCount];
    private readonly float[][] _moistureStripes = new float[MoistureStripeCount][];

    private CavernPocketTiles()
    {
        for (int i = 0; i < MoistureStripeCount; i++)
        {
            _moistureStripes[i] = new float[MoistureStripeLength];
        }
    }

    /// <summary>Takes the tiles of a finished floor around <paramref name="site"/>.</summary>
    public static CavernPocketTiles From(ulong seed, in CaveEntranceSite site, CavernFloor floor, FractalNoise2D floorNoise)
    {
        CavernPocketTiles tiles = new();
        for (int y = 0; y < CavernPocketPlan.GridSize; y++)
        {
            int wy = site.TileY + (y - CavernPocketPlan.HalfExtent);
            for (int x = 0; x < CavernPocketPlan.GridSize; x++)
            {
                int wx = site.TileX + (x - CavernPocketPlan.HalfExtent);
                int idx = (y * CavernPocketPlan.GridSize) + x;
                bool isSolid = !floor.IsWalkable(x, y);
                byte height = floor.HeightAt(x, y);
                float detail = floorNoise.Evaluate(wx * 0.15f, wy * 0.15f, octaves: 2);
                byte variant = CavernTileVariant.Of(seed, wx, wy);

                tiles._packedState[idx] = (byte)((isSolid ? SolidBit : 0) | (height & HeightMask));
                tiles._variants[idx] = variant;
                int stripe = idx / MoistureStripeLength;
                int offset = idx - (stripe * MoistureStripeLength);
                tiles._moistureStripes[stripe][offset] = Math.Clamp(detail, 0.25f, 0.75f);
            }
        }

        return tiles;
    }

    /// <summary>Gets the tile at a place of the grid, which the caller has found to lie in it.</summary>
    public MapTile At(int idx)
    {
        byte packed = _packedState[idx];
        bool isSolid = (packed & SolidBit) != 0;
        byte height = (byte)(packed & HeightMask);
        int stripe = idx / MoistureStripeLength;
        int offset = idx - (stripe * MoistureStripeLength);

        return new MapTile(
            BiomeKind.Cavern,
            Elevation: isSolid ? 0.85f : 0.45f + (height * 0.12f),
            Temperature: 0.42f,
            Moisture: _moistureStripes[stripe][offset],
            IsSolid: isSolid,
            Variant: _variants[idx],
            HeightLevel: height);
    }
}
