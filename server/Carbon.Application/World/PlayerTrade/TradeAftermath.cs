// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Deeds;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Simulation.World;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>What follows for a character whose bag a trade changed (ADR-059).</summary>
internal sealed class TradeAftermath(
    CharacterProgressionService progression,
    CharacterChanges changes,
    CharacterPersistenceService persistence,
    PlayerUpdateReplicator updates,
    AchievementRecorder achievements,
    WorldSimulation simulation)
{
    public void OnTradedLocked(PlayerState state)
    {
        progression.RecomputeDerivedStats(state);
        changes.MarkDirty(state, inventoryChanged: true);
        persistence.MarkTraded(state.SourceCharacter.Id);
        updates.StageStats(state, leveledUp: false);
        achievements.OnAchievementDeedLocked(state, AchievementDeed.TradeCompleted);
        if (simulation.Entities.HasTransform(state.Entity))
        {
            updates.StageEquipment(state, simulation.Entities.GetTransform(state.Entity).Position);
        }
    }
}
