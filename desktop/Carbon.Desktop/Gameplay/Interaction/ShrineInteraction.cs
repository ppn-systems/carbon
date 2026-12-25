// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Interaction;
using Carbon.Desktop.Abstractions.World.Travel;
using Carbon.Maps.Building;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>Offers prayer at an ancient shrine within reach that the character has not used today (ADR-126).</summary>
internal static class ShrineInteraction
{
    public static bool TryGetCandidate(
        IWorldSession session,
        BuildingGrid buildings,
        Vector2 player,
        float tileSize,
        int tileX,
        int tileY,
        out InteractionCandidate candidate)
    {
        candidate = default;
        if (!session.ChunkWorld.TryGetPropAt(tileX, tileY, out MapProp prop) ||
            prop.Type != MapPropKind.AncientShrine ||
            session.Shrines.IsSpent(tileX, tileY, ShrineView.DayOf(DateTimeOffset.UtcNow)))
        {
            return false;
        }

        ThingReach reach = InteractionReach.Of(MapPropKind.AncientShrine, session.BuildReachTiles);
        if (!reach.Covers(player, tileSize, tileX, tileY) ||
            !StationReach.CanReachTile(buildings, player, tileSize, tileX, tileY, reach.WholeTiles, allowTargetBarrier: false))
        {
            return false;
        }

        Vector2 centre = new((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);
        candidate = new InteractionCandidate(
            new InteractionTarget(InteractionKind.Shrine, centre, 0UL, tileX, tileY), reach.FarthestPx(tileSize));
        return true;
    }
}
