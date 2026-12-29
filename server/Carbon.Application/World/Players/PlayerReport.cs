// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Stamina;
using Carbon.Application.World.StatusEffects;
using Carbon.Application.World.Water;
using Carbon.Simulation.Networking;

namespace Carbon.Application.World.Players;

/// <summary>What one player is told about the world and about themself in a tick. Call under the world lock.</summary>
internal sealed class PlayerReport(
    IWorldClock clock,
    AoiReplicator replication,
    PlayerUpdateReplicator updates,
    OwnerStatusSync statuses,
    OxygenService oxygen,
    StaminaService stamina)
{
    private const ulong StatsPeriodTicks = 10UL;

    /// <summary>Begins to tell all players anew.</summary>
    public void StartRoundLocked() => replication.StartRound();

    /// <summary>Sends what is around the player.</summary>
    public void SendSurroundingsLocked(PlayerState observer, Vector2 position)
    {
        EntityDirtyMask selfDirty = replication.ReplicateTo(
            observer.Session.ConnectionId,
            observer.Session.PlayerNetworkId,
            observer.Entity,
            position,
            observer.LastClientTick,
            clock.CurrentTick);
        if ((selfDirty & EntityDirtyMask.Transform) != 0)
        {
            observer.IsPersistenceDirty = true;
        }
    }

    /// <summary>Sends the player's status effects and breath.</summary>
    public void SendConditionLocked(PlayerState observer)
    {
        statuses.QueueStatusEffectSyncLocked(observer);
        oxygen.QueueSync(observer);
    }

    /// <summary>Sends stats and stamina, after what this tick's attacks and pickups changed.</summary>
    public void SendStatsLocked(PlayerState observer)
    {
        if (observer.IsStatsDirty || (clock.CurrentTick % StatsPeriodTicks) == 0UL)
        {
            updates.StageStats(observer, observer.HasLeveledUpPending);
            observer.IsStatsDirty = false;
        }

        stamina.QueueStatusIfChanged(observer);
    }
}
