// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Simulation.Networking;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Tower;

/// <summary>ADR-095 D4: a climber never stays dead or hurt; only the run is lost. Call under the world lock.</summary>
internal sealed class TowerClimbers(WorldSimulation simulation, StatusEffectService statusEffects)
{
    /// <summary>Full health and no effects.</summary>
    public void Restore(PlayerState climber)
    {
        HealthComponent hp = simulation.Entities.GetHealth(climber.Entity);
        simulation.Entities.SetHealth(climber.Entity, new HealthComponent(hp.Max, hp.Max));
        simulation.MarkDirty(climber.Entity, EntityDirtyMask.Health);
        statusEffects.Clear(climber.Entity);
        climber.IsStatsDirty = true;
    }
}
