// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Hud.Common.Labels;

/// <summary>How far the player may walk from an NPC before the window it opened closes.</summary>
internal static class StationNpcReach
{
    /// <summary>Past the reach that opens a window, so standing on its edge does not make the window flicker.</summary>
    public const float SlackPx = 10f;

    /// <summary>A trader walks about while its window is open, so its window allows a few steps more.</summary>
    public const float TraderSlackPx = 15f;

    /// <summary>Gets whether the NPC is still in the world within <see cref="InteractionReach.TalkPx"/> and <paramref name="slackPx"/>, hand to hand.</summary>
    public static bool IsWithin(IWorldTerrainView session, ulong npcNetworkId, float slackPx = SlackPx)
    {
        if (npcNetworkId == 0UL)
        {
            return false;
        }

        Vector2 me = session.LocalPlayerInterpolatedPosition;
        float reach = InteractionReach.TalkPx + slackPx;
        IReadOnlyList<RemoteEntityView> remotes = session.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView remote = remotes[i];
            if (remote.NetworkId == npcNetworkId && remote.Kind == EntityKind.Npc)
            {
                return session.ChunkWorld.Hand.ReachesPoint(me, remote.Position, reach);
            }
        }

        return false;
    }
}
