// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Maps.Building;
using Carbon.Progression.Actors;

namespace Carbon.Desktop.Hud.Windows.Stations;

/// <summary>Whether the player still stands by an auctioneer.</summary>
/// <param name="terrain">Where the player and those around stand.</param>
/// <param name="npcs">What each of them offers.</param>
internal sealed class AuctioneerReach(IWorldTerrainView terrain, INpcCapabilityLookup npcs)
{
    private const float CloseSlackPx = 16f;

    // Any auctioneer near enough will do; the slack keeps the window from closing at the edge of the reach that opens it.
    public bool IsNear()
    {
        Vector2 me = terrain.LocalPlayerInterpolatedPosition;
        IReadOnlyList<RemoteEntityView> remotes = terrain.RemoteEntities;
        float reach = InteractionReach.TalkPx + CloseSlackPx;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView entity = remotes[i];
            if (entity.Kind == EntityKind.Npc && (npcs.GetNpcCapabilities(entity.ArchetypeId) & NpcCapabilities.Auction) != 0 &&
                terrain.ChunkWorld.Hand.ReachesPoint(me, entity.Position, reach))
            {
                return true;
            }
        }

        return false;
    }
}
