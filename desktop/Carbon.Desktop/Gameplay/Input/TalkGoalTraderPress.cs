// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Interaction;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Gameplay.Trade;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>
/// A click on a trader whom a quest sends the player to talk to opens the talk, not the trade. From beyond the reach of
/// the other NPC clicks it is a click on a trader like any other.
/// </summary>
internal sealed class TalkGoalTraderPress(IWorldSession session, TradeInteraction trade, IWindowOpener windows) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        if (!trade.TryFindClicked(press.Cursor, out ulong trader))
        {
            return false;
        }

        Vector2 player = session.LocalPlayerInterpolatedPosition;
        IReadOnlyList<RemoteEntityView> remotes = session.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView npc = remotes[i];
            if (npc.NetworkId == trader)
            {
                return session.IsQuestGoalNpc(npc.ArchetypeId) &&
                    Vector2.DistanceSquared(player, npc.Position) <= StationReach.NpcPx * StationReach.NpcPx &&
                    windows.TryOpen(new InteractionTarget(InteractionKind.Quest, npc.Position, npc.NetworkId, 0, 0));
            }
        }

        return false;
    }
}
