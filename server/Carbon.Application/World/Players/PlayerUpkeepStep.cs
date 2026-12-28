// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Progression;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Players;

/// <summary>
/// After the simulation, for every player: new ground, healing, the loot at their feet, training and what their gear
/// makes of them. All of it may change a body, so it is done for everybody before anybody is told (ADR-169). Call under
/// the world lock.
/// </summary>
internal sealed class PlayerUpkeepStep(
    PlayerRegistry players,
    WorldSimulation simulation,
    PlayerExploration exploration,
    HealthRegeneration regeneration,
    GroundLootPickupService lootPickup,
    SkillTrainingPulse training,
    WornGear gear)
{
    /// <summary>Keeps the players up one by one.</summary>
    public void StepLocked()
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState player = pair.Value;
            if (!simulation.Entities.IsAlive(player.Entity) || !simulation.Entities.HasTransform(player.Entity))
            {
                continue;
            }

            Vector2 position = simulation.Entities.GetTransform(player.Entity).Position;
            exploration.StepLocked(player, position);
            regeneration.StepLocked(player);

            // ADR-124 D5: nobody is there to pick anything up.
            if (player.IsLingering)
            {
                continue;
            }

            // Auto-collect nearby stackable/bag ground loot within 32px after brief drop grace period.
            if (!player.IsDead && player.Bout is null)
            {
                lootPickup.CollectNearbyGroundLoot(player, position);
            }

            training.StepLocked(player);
            gear.SyncLocked(player);
        }

        foreach (KeyValuePair<ulong, PlayerState> pair in players.Spectators)
        {
            PlayerState spectator = pair.Value;
            if (simulation.Entities.HasTransform(spectator.Entity))
            {
                _ = exploration.TryStreamLocked(spectator, simulation.Entities.GetTransform(spectator.Entity).Position);
            }
        }
    }
}
