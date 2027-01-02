// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.AI.Steering;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Monsters.Stalking;

/// <summary>
/// The light that stands in the world (ADR-231 D4): what a building or a fire lights, and the ground near lava. The light a
/// player carries is judged apart, as the distance it keeps from them.
/// </summary>
internal sealed class StalkLighting(ChunkWorld2D world, float tileSize, int lavaTiles) : IStalkLight
{
    public bool IsLit(Vector2 position)
    {
        (int x, int y) = TileSpace.TileOf(position, tileSize);
        return this.IsLitTile(x, y);
    }

    public bool IsLitTile(int x, int y)
    {
        if (world.Buildings.Lights.IsInLight(x, y))
        {
            return true;
        }

        for (int dy = -lavaTiles; dy <= lavaTiles; dy++)
        {
            for (int dx = -lavaTiles; dx <= lavaTiles; dx++)
            {
                if ((dx * dx) + (dy * dy) > lavaTiles * lavaTiles)
                {
                    continue;
                }

                MapTile tile = world.Ground.PeekTile(x + dx, y + dy);
                if (BiomeLand.IsLava(in tile))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
