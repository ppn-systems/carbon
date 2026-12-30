// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Persistence.Characters;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Simulation.World;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>What follows for a character whose bag a trade changed (ADR-059).</summary>
internal sealed class TradeAftermath(
    DerivedStats derived,
    CharacterChanges changes,
    CharacterExchanges exchanges,
    PlayerUpdateReplicator updates,
    AchievementRecorder achievements,
    WorldSimulation simulation)
{
    public void OnTradedLocked(PlayerState state)
    {
        derived.Recompute(state);
        changes.MarkDirty(state, inventoryChanged: true);
        exchanges.MarkTraded(state.SourceCharacter.Id);
        updates.StageStats(state, leveledUp: false);
        achievements.OnAchievementDeedLocked(state, AchievementDeed.TradeCompleted);
        if (simulation.Entities.HasTransform(state.Entity))
        {
            updates.StageEquipment(state, simulation.Entities.GetTransform(state.Entity).Position);
        }
    }
}
