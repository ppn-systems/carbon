// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Core;
using Carbon.Contracts.Adventures.WorldBosses;
using Carbon.Contracts.Social.Notices;
using Carbon.Economy.WorldBoss;
using Carbon.Simulation.World;

namespace Carbon.Application.World.WorldBoss.Rewards;

/// <summary>Ends a fight: the boss is defeated, or it escapes and pays nothing. Call under the world lock.</summary>
internal sealed class WorldBossEnd(
    WorldBossFight fight,
    WorldBossSpoils spoils,
    WorldSimulation simulation,
    Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
    WorldBossAnnouncements announcements,
    WorldTables tables)
{
    /// <summary>Takes a killed monster; true when it was the event boss, which pays only through its claims.</summary>
    public bool TryTakeKilledLocked(ulong monsterNetworkId)
    {
        if (fight.Phase != WorldBossPhase.Active || !fight.IsBoss(monsterNetworkId) || tables.WorldBoss is not { } table)
        {
            return false;
        }

        _ = actorsByNetworkId.Remove(monsterNetworkId);
        this.EndLocked(table, WorldBossPhase.Defeated);
        return true;
    }

    public void EndLocked(WorldBossTable table, WorldBossPhase outcome)
    {
        if (outcome == WorldBossPhase.Defeated)
        {
            spoils.ClaimLocked(table.Settings);
        }
        else if (simulation.Entities.IsAlive(fight.Entity))
        {
            _ = actorsByNetworkId.Remove(fight.NetworkId);
            simulation.DespawnEntity(fight.Entity);
        }

        fight.End(outcome, table.Settings.ResultSeconds);
        announcements.Add(
            outcome == WorldBossPhase.Defeated ? SystemNoticeKind.WorldBossDefeated : SystemNoticeKind.WorldBossEscaped,
            [fight.Monster]);
    }
}
