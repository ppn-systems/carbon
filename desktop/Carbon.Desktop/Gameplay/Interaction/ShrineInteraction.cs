// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Interaction;
using Carbon.Maps.Building;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>Offers prayer at an ancient shrine within reach that the character has not used today (ADR-126).</summary>
internal static class ShrineInteraction
{
    public static bool TryGetCandidate(
        IWorldSession session,
        Vector2 player,
        int tileX,
        int tileY,
        out InteractionCandidate candidate)
    {
        candidate = default;
        if (!session.ChunkWorld.Props.TryPeekPropAt(tileX, tileY, out MapProp prop) ||
            prop.Type != MapPropKind.AncientShrine ||
            session.Travel.Shrines.IsSpent(tileX, tileY))
        {
            return false;
        }

        ThingReach reach = InteractionReach.Of(MapPropKind.AncientShrine, session.BuildReachTiles);
        if (!session.ChunkWorld.Hand.ReachesTile(player, tileX, tileY, reach))
        {
            return false;
        }

        float tileSize = session.ChunkWorld.TileSize;
        Vector2 centre = new((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);
        candidate = new InteractionCandidate(
            new InteractionTarget(InteractionKind.Shrine, centre, 0UL, tileX, tileY), reach.FarthestPx(tileSize));
        return true;
    }
}
