// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Maps.Building;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>Offers prayer at an ancient shrine within reach that the character has not used today (ADR-126).</summary>
internal static class ShrineInteraction
{
    public static bool TryGetCandidate(
        IWorldTerrainView terrain,
        ITravelSession travel,
        IWorldConstructionView construction,
        Vector2 player,
        int tileX,
        int tileY,
        out InteractionCandidate candidate)
    {
        candidate = default;
        if (!terrain.ChunkWorld.Props.TryPeekPropAt(tileX, tileY, out MapProp prop) ||
            prop.Type != MapPropKind.AncientShrine ||
            travel.Shrines.IsSpent(tileX, tileY))
        {
            return false;
        }

        ThingReach reach = InteractionReach.Of(MapPropKind.AncientShrine, construction.BuildReachTiles);
        if (!terrain.ChunkWorld.Hand.ReachesTile(player, tileX, tileY, reach))
        {
            return false;
        }

        float tileSize = terrain.ChunkWorld.TileSize;
        Vector2 centre = new((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);
        candidate = new InteractionCandidate(
            new InteractionTarget(InteractionKind.Shrine, centre, 0UL, tileX, tileY), reach.FarthestPx(tileSize));
        return true;
    }
}
