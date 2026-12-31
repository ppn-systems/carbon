// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Players.Steps;

/// <summary>
/// The round of telling: for every player with a connection, what they see and what they are told about themself. It
/// changes no body; what does runs before it. Call under the world lock.
/// </summary>
internal sealed class PlayerObservationStep(PlayerRegistry players, WorldSimulation simulation, PlayerReport report)
{
    /// <summary>Serves the players one by one.</summary>
    public void StepLocked()
    {
        report.StartRoundLocked();
        foreach (KeyValuePair<ulong, PlayerState> pair in players.Everyone)
        {
            PlayerState observer = pair.Value;

            // ADR-124 D5: nobody is there to be told anything.
            if (observer.IsLingering || !simulation.Entities.IsAlive(observer.Entity) || !simulation.Entities.HasTransform(observer.Entity))
            {
                continue;
            }

            report.SendSurroundingsLocked(observer, simulation.Entities.GetTransform(observer.Entity).Position);
            report.SendConditionLocked(observer);
            report.SendStatsLocked(observer);
        }
    }
}
