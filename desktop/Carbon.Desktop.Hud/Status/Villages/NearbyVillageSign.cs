// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Hud.Status.Villages;

/// <summary>The village sign the hero stands by (ADR-152 D5).</summary>
internal static class NearbyVillageSign
{
    /// <summary>UI: within how many tiles of a sign its caption is shown; nothing is done at that distance.</summary>
    public const float CaptionTiles = 3f;

    /// <summary>Finds the nearest sign within <see cref="CaptionTiles"/> of the hero. Allocation-free.</summary>
    public static bool TryFind(IWorldTerrainView terrain, out int tileX, out int tileY)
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
                    structure.Type == StructureKind.VillageSign)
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
