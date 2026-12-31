// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Gameplay.Trade;

namespace Carbon.Desktop.Gameplay.Input.WorldPresses;

/// <summary>
/// A click on a trader whom a quest sends the player to talk to opens the talk, not the trade. From beyond the reach of
/// the other NPC clicks it is a click on a trader like any other.
/// </summary>
internal sealed class TalkGoalTraderPress(IWorldTerrainView terrain, IQuestSession quests, TraderSearch traders, IWindowOpener windows) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        if (!traders.TryFindClicked(press.Cursor, out ulong trader))
        {
            return false;
        }

        Vector2 player = terrain.LocalPlayerInterpolatedPosition;
        IReadOnlyList<RemoteEntityView> remotes = terrain.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView npc = remotes[i];
            if (npc.NetworkId == trader)
            {
                return quests.IsGoalNpc(npc.ArchetypeId) &&
                    WindowOpener.IsInClickReach(terrain.ChunkWorld.Hand, player, npc.Position) &&
                    windows.TryOpen(new InteractionTarget(InteractionKind.Quest, npc.Position, npc.NetworkId, 0, 0));
            }
        }

        return false;
    }
}
