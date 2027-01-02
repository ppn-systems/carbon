// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;
using Carbon.Maps.Underworld;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Monsters.Stalking;

/// <summary>The places of a hunt: how far the way up is, and where the one that follows may be born.</summary>
internal sealed class StalkGround(ChunkWorld2D world, StalkLighting lighting, float tileSize)
{
    private const int BirthTries = 16;

    public bool IsNearAscent(Vector2 position, int radiusTiles)
    {
        (int x, int y) = TileSpace.TileOf(position, tileSize);
        if (world.Generator.Caves is { } caves && caves.TryGetNearTile(x, y, radiusTiles, out _))
        {
            return true;
        }

        if (world.Generator is not IDeepShaftSites shafts)
        {
            return false;
        }

        (int minX, int minY) = CaveEntranceResolver.CellOfTile(x - radiusTiles, y - radiusTiles);
        (int maxX, int maxY) = CaveEntranceResolver.CellOfTile(x + radiusTiles, y + radiusTiles);
        for (int cellY = minY; cellY <= maxY; cellY++)
        {
            for (int cellX = minX; cellX <= maxX; cellX++)
            {
                if (shafts.TryGetDeepShaft(cellX, cellY, out (int TileX, int TileY) way))
                {
                    long dx = x - way.TileX;
                    long dy = y - way.TileY;
                    if ((dx * dx) + (dy * dy) <= (long)radiusTiles * radiusTiles)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    // Open, unlit ground at the born distance from the target; whether anybody sees it is the caller's to judge.
    public bool TryPick(Vector2 target, StalkerConfig config, ref DeterministicRandom random, out Vector2 position)
    {
        float reach = config.BornTiles * tileSize;
        for (int i = 0; i < BirthTries; i++)
        {
            float angle = random.NextFloat(0f, MathF.Tau);
            Vector2 at = target + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * reach);
            (int x, int y) = TileSpace.TileOf(at, tileSize);
            if (world.NavGrid.IsWalkable(x, y) && !lighting.IsLitTile(x, y))
            {
                position = TileSpace.Middle(x, y, tileSize);
                return true;
            }
        }

        position = default;
        return false;
    }
}
