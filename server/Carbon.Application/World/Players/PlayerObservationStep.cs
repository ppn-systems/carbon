// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Progression;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Players;

/// <summary>
/// After the simulation, for every player: new ground, what they see, regeneration, the loot at their feet and what
/// they are told about themself. Call under the world lock.
/// </summary>
internal sealed class PlayerObservationStep(
    PlayerRegistry players,
    WorldSimulation simulation,
    PlayerExploration exploration,
    PlayerReport report,
    HealthRegeneration regeneration,
    GroundLootPickupService lootPickup,
    SkillTrainingPulse training)
{
    /// <summary>Serves the players one by one.</summary>
    public void StepLocked()
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState observer = pair.Value;
            if (!simulation.Entities.IsAlive(observer.Entity) || !simulation.Entities.HasTransform(observer.Entity))
            {
                continue;
            }

            Vector2 position = simulation.Entities.GetTransform(observer.Entity).Position;
            exploration.StepLocked(observer, position);

            // ADR-124 D5: nobody is there to be told anything, or to pick anything up.
            if (observer.IsLingering)
            {
                regeneration.StepLocked(observer);
                continue;
            }

            report.SendSurroundingsLocked(observer, position);
            regeneration.StepLocked(observer);

            // Auto-collect nearby stackable/bag ground loot within 32px after brief drop grace period.
            if (!observer.IsDead && observer.Bout is null)
            {
                lootPickup.CollectNearbyGroundLoot(observer, position);
            }

            report.SendConditionLocked(observer);
            training.StepLocked(observer);
            report.SendStatsLocked(observer);
        }
    }
}
