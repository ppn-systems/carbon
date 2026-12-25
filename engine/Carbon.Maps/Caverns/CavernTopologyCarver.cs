// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Noise;
using Carbon.Primitives.Hashing;

namespace Carbon.Maps.Caverns;

/// <summary>
/// Carves the multi-chamber, 100%-connected subterranean topology and terrain tiles for one
/// <see cref="CavernPocketPlan"/> (ADR-076).
/// </summary>
internal static class CavernTopologyCarver
{
    public static void Carve(
        ulong seed,
        ulong pocketSeed,
        in CaveEntranceSite site,
        FractalNoise2D floorNoise,
        CavernFloor floor,
        byte[] packedState,
        byte[] variants,
        float[][] moistureStripes,
        int moistureStripeLength,
        out bool hasGrandHall,
        out (int TileX, int TileY) grandHallBossTile,
        out (int TileX, int TileY) grandHallChestTile)
    {
        CavernLayout layout = CavernLayout.Draw(pocketSeed);
        FractalNoise2D wallNoise = new(pocketSeed ^ 0x9E3779B97F4A7C15UL);
        floor.Shape(layout, wallNoise, floorNoise);

        hasGrandHall = TrySelectGrandHallSites(layout.Chambers, floor, in site, out grandHallBossTile, out grandHallChestTile);
        BuildTiles(seed, site, floor, floorNoise, packedState, variants, moistureStripes, moistureStripeLength);
    }

    private static void BuildTiles(
        ulong seed,
        in CaveEntranceSite site,
        CavernFloor floor,
        FractalNoise2D floorNoise,
        byte[] packedState,
        byte[] variants,
        float[][] moistureStripes,
        int moistureStripeLength)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        const int GridSize = CavernPocketPlan.GridSize;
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
                byte variant = (byte)(SpatialHash.Hash32(seed, wx, wy, 0xCA7E41UL) & 0xFFU);

                packedState[idx] = (byte)((isSolid ? 0x80 : 0) | (height & 0x03));
                variants[idx] = variant;
                int stripe = idx / moistureStripeLength;
                int offset = idx - (stripe * moistureStripeLength);
                moistureStripes[stripe][offset] = Math.Clamp(detail, 0.25f, 0.75f);
            }
        }
    }

    private static bool TrySelectGrandHallSites(
        IReadOnlyList<CavernChamber> chambers,
        CavernFloor floor,
        in CaveEntranceSite site,
        out (int TileX, int TileY) bossTile,
        out (int TileX, int TileY) chestTile)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        const int GridSize = CavernPocketPlan.GridSize;
        const int MinExitDistSq = 12 * 12;

        CavernChamber? primary = null;
        float bestArea = -1f;
        for (int i = 0; i < chambers.Count; i++)
        {
            CavernChamber ch = chambers[i];
            if (ch.Kind != CavernChamberKind.GrandHall)
            {
                continue;
            }

            float area = ch.RadiusX * ch.RadiusY;
            if (area > bestArea)
            {
                bestArea = area;
                primary = ch;
            }
        }

        if (primary is null)
        {
            bossTile = default;
            chestTile = default;
            return false;
        }

        int centerX = Math.Clamp(HalfExtent + (int)MathF.Round(primary.Value.LocalX), 2, GridSize - 3);
        int centerY = Math.Clamp(HalfExtent + (int)MathF.Round(primary.Value.LocalY), 2, GridSize - 3);

        if (!floor.TryFindWalkableNear(centerX, centerY, maxRadius: 14, MinExitDistSq, (-1, -1), preferMargin: true, out (int X, int Y) bossLocal) &&
            !floor.TryFindWalkableNear(centerX, centerY, maxRadius: 14, MinExitDistSq, (-1, -1), preferMargin: false, out bossLocal))
        {
            bossTile = default;
            chestTile = default;
            return false;
        }

        int targetChestX = Math.Clamp(bossLocal.X + 2, 2, GridSize - 3);
        int targetChestY = bossLocal.Y;
        if (!floor.TryFindWalkableNear(targetChestX, targetChestY, maxRadius: 6, MinExitDistSq, bossLocal, preferMargin: true, out (int X, int Y) chestLocal) &&
            !floor.TryFindWalkableNear(bossLocal.X, bossLocal.Y, maxRadius: 8, MinExitDistSq, bossLocal, preferMargin: false, out chestLocal))
        {
            bossTile = default;
            chestTile = default;
            return false;
        }

        bossTile = (site.TileX + (bossLocal.X - HalfExtent), site.TileY + (bossLocal.Y - HalfExtent));
        chestTile = (site.TileX + (chestLocal.X - HalfExtent), site.TileY + (chestLocal.Y - HalfExtent));
        return true;
    }

}
