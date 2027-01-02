// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Ports;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.App.Hud.Status.Targeting;

/// <summary>The thing with words the hero stands by: a village sign (ADR-152 D5) or a carved stone of a ruin.</summary>
internal static class NearbyCaption
{
    /// <summary>UI: within how many tiles its caption is shown; nothing is done at that distance.</summary>
    public const float CaptionTiles = 3f;

    /// <summary>Finds the nearest one of a kind within <see cref="CaptionTiles"/> of the hero. Allocation-free.</summary>
    public static bool TryFind(IWorldTerrainView terrain, StructureKind kind, out int tileX, out int tileY)
    {
        float size = terrain.ChunkWorld.TileSize;
        Vector2 hero = terrain.LocalPlayerInterpolatedPosition / size;
        int heroX = (int)MathF.Floor(hero.X);
        int heroY = (int)MathF.Floor(hero.Y);
        const int Span = (int)CaptionTiles + 1;
        float best = CaptionTiles * CaptionTiles;
        bool found = false;
        tileX = 0;
        tileY = 0;
        for (int y = heroY - Span; y <= heroY + Span; y++)
        {
            for (int x = heroX - Span; x <= heroX + Span; x++)
            {
                float away = Vector2.DistanceSquared(hero, new Vector2(x + 0.5f, y + 0.5f));
                if (away <= best && terrain.ChunkWorld.Buildings.TryGetStructure(x, y, out StructureTile structure) &&
                    structure.Type == kind)
                {
                    best = away;
                    tileX = x;
                    tileY = y;
                    found = true;
                }
            }
        }

        return found;
    }
}
