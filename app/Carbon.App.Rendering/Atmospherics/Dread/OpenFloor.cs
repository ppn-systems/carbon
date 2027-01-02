// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.Atmospherics.Dread;

/// <summary>What lies on a tile of the ground the client holds, for what is drawn where nothing else is. Allocation-free.</summary>
internal static class OpenFloor
{
    // A prop this many tiles from the middle of a tile still stands on or beside it.
    private const float PropSpan = 1.2f;

    /// <summary>Gets whether a tile is dry floor with no prop on or beside it and no structure on it.</summary>
    public static bool Is(ChunkWorld2D world, int tileX, int tileY) =>
        world.Ground.PeekTile(tileX, tileY).IsDryGround &&
        !world.Buildings.TryGetStructure(tileX, tileY, out _) &&
        !HoldsProp(world, tileX, tileY, PropSpan, crystalsOnly: false);

    /// <summary>Gets whether a tile is water.</summary>
    public static bool IsWater(ChunkWorld2D world, int tileX, int tileY)
    {
        MapTile tile = world.Ground.PeekTile(tileX, tileY);
        return WaterWading.IsWater(tile.Biome) && !world.Buildings.TryGetStructure(tileX, tileY, out _);
    }

    /// <summary>Gets whether a tile lies in water, water all around it, with nothing standing there.</summary>
    public static bool IsOpenWater(ChunkWorld2D world, int tileX, int tileY)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (!IsWater(world, tileX + dx, tileY + dy))
                {
                    return false;
                }
            }
        }

        return !HoldsProp(world, tileX, tileY, PropSpan, crystalsOnly: false);
    }

    /// <summary>Gets whether a tile is solid rock: neither water nor molten.</summary>
    public static bool IsRock(ChunkWorld2D world, int tileX, int tileY)
    {
        MapTile tile = world.Ground.PeekTile(tileX, tileY);
        return tile.IsSolid && !tile.IsLava && !WaterWading.IsWater(tile.Biome);
    }

    /// <summary>Gets whether a crystal wide enough to show a figure stands on a tile.</summary>
    public static bool HoldsCrystal(ChunkWorld2D world, int tileX, int tileY) => HoldsProp(world, tileX, tileY, 0.75f, crystalsOnly: true);

    /// <summary>Finds the wide crystal that stands at a place: within a tile of it, the nearest.</summary>
    public static bool TryFindCrystal(ChunkWorld2D world, Vector2 place, out MapProp crystal)
    {
        float tileSize = world.TileSize;
        float chunk = Chunk2D.Size * tileSize;
        float nearest = tileSize * tileSize;
        bool found = false;
        crystal = default;
        for (int cy = (int)MathF.Floor((place.Y - tileSize) / chunk); cy <= (int)MathF.Floor((place.Y + tileSize) / chunk); cy++)
        {
            for (int cx = (int)MathF.Floor((place.X - tileSize) / chunk); cx <= (int)MathF.Floor((place.X + tileSize) / chunk); cx++)
            {
                if (!world.Chunks.TryGet(cx, cy, out Chunk2D? held) || held is null)
                {
                    continue;
                }

                for (int i = 0; i < held.Props.Count; i++)
                {
                    MapProp prop = held.Props[i];
                    float distance = Vector2.DistanceSquared(prop.WorldPosition, place);
                    if (IsCrystal(prop.Type) && !prop.Destructibility.IsDestroyed && distance <= nearest)
                    {
                        (crystal, nearest, found) = (prop, distance, true);
                    }
                }
            }
        }

        return found;
    }

    private static bool HoldsProp(ChunkWorld2D world, int tileX, int tileY, float reach, bool crystalsOnly)
    {
        float tileSize = world.TileSize;
        Vector2 middle = new((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);
        float span = reach * tileSize;
        float chunk = Chunk2D.Size * tileSize;
        int lastY = (int)MathF.Floor((middle.Y + span) / chunk);
        int lastX = (int)MathF.Floor((middle.X + span) / chunk);
        for (int cy = (int)MathF.Floor((middle.Y - span) / chunk); cy <= lastY; cy++)
        {
            for (int cx = (int)MathF.Floor((middle.X - span) / chunk); cx <= lastX; cx++)
            {
                if (world.Chunks.TryGet(cx, cy, out Chunk2D? held) && held is not null && Holds(held, middle, span, crystalsOnly))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool Holds(Chunk2D chunk, Vector2 middle, float span, bool crystalsOnly)
    {
        for (int i = 0; i < chunk.Props.Count; i++)
        {
            MapProp prop = chunk.Props[i];
            if ((!crystalsOnly || IsCrystal(prop.Type)) && !prop.Destructibility.IsDestroyed &&
                Vector2.DistanceSquared(prop.WorldPosition, middle) <= span * span)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCrystal(MapPropKind kind) => kind is
        MapPropKind.CrystalSpire or MapPropKind.CrystalFan or MapPropKind.GeodeBoulder;
}
