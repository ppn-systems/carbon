// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Spawning;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Hud.Elements.Trackers;

/// <summary>
/// The card of a tower or rift run stands where a boss at the north of the arena does: it folds away while one arrives
/// (ADR-134), until the view has leaned back.
/// </summary>
internal static class RunCardFold
{
    /// <summary>Whether a boss in view is arriving, or the view still leans from it.</summary>
    public static bool IsFolded(IWorldTerrainView terrain)
    {
        IReadOnlyList<RemoteEntityView> remotes = terrain.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView boss = remotes[i];
            if (boss.Kind == EntityKind.Monster && boss.Rank == MonsterRank.Boss && boss.ArrivalSeconds < MonsterArrival.BossSeconds + ArrivalBeats.LeanOutSeconds)
            {
                return true;
            }
        }

        return false;
    }
}
