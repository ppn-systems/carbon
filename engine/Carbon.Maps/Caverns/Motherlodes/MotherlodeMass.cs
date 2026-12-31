// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Data;

namespace Carbon.Maps.Caverns.Motherlodes;

/// <summary>
/// Makes the prop of a motherlode (ADR-194 D8): each of its four stages takes as many blows as four veins of its ore and
/// asks the tool that ore asks.
/// </summary>
internal static class MotherlodeMass
{
    /// <summary>How many veins' blows one stage takes.</summary>
    public const int VeinsPerStage = 4;

    /// <summary>The radius of the mass, a little under one and a half tiles at 32 units a tile.</summary>
    public const float Radius = 40f;

    public static CavernPropEntry Make(int worldX, int worldY, MapPropKind ore, float tileSize)
    {
        PropDestructibility vein = MapProp.BaselineDestructibility(ore);
        CavernPropLook look = CavernPropLook.Of(ore);
        PropSite site = new(
            (Chunk2D.ToLocalCoord(worldX), Chunk2D.ToLocalCoord(worldY)),
            new Vector2(TileSpace.Middle(worldX, tileSize), TileSpace.Middle(worldY, tileSize)));
        PropColors colors = new(Primary: look.Primary, Secondary: look.Secondary);
        MapProp mass = MapProp.Create(MapPropKind.Motherlode, in site, Radius, isSolid: true, colors) with
        {
            Destructibility = PropDestructibility.Create(
                vein.MaxDurability * VeinsPerStage * MotherlodeStages.Count, vein.HarvestTier),
        };
        return new CavernPropEntry(Chunk2D.ToChunkCoord(worldX), Chunk2D.ToChunkCoord(worldY), mass);
    }
}
