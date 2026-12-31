// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Tower;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat.Damage;

/// <summary>Who may be hurt at all by a blow of the world. Call under the world lock.</summary>
internal sealed class PlayerHarm(WorldSimulation simulation, TowerFates? tower, IWorldClock clock)
{
    /// <summary>Whether a blow may reach <paramref name="victim"/>, whom <paramref name="target"/> stands for.</summary>
    public bool MayHurtLocked(PlayerState victim, Entity target) =>
        simulation.Entities.IsAlive(target) &&
        simulation.Entities.HasHealth(target) &&
        !victim.IsUnharmable(clock.CurrentTick) &&
        // A player on the way out of the tower is past harming.
        !(tower is not null && tower.IsLeavingTowerLocked(victim));
}
