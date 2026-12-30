// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Creatures.Pets;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Pets;

/// <summary>The pets' step of the fixed tick: every owner whose pets have something to do has a turn. Call under the world lock.</summary>
internal sealed class PetStep(PetRules? rules, PlayerRegistry players, WorldSimulation simulation, PetOwnerTurn turn)
{
    public void StepLocked(float dt)
    {
        if (rules is null)
        {
            return;
        }

        foreach (KeyValuePair<ulong, PlayerState> kvp in players)
        {
            PlayerState state = kvp.Value;
            if ((state.Pets.Count > 0 || state.Companion.News.IsDue || state.Companion.Body.IsOut) &&
                simulation.Entities.IsAlive(state.Entity) && simulation.Entities.HasTransform(state.Entity))
            {
                turn.StepLocked(state, rules, dt);
            }
        }
    }
}
