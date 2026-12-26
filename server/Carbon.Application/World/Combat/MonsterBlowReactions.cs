// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Boats;
using Carbon.Application.World.Mounts;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Tower;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Combat;

/// <summary>What else in the world answers a blow on a player. Call under the world lock.</summary>
internal sealed class MonsterBlowReactions(
    TowerFates? tower,
    BoatService boats,
    MountService mounts,
    PlayerRest rest,
    BlowInterruption interruption,
    RiftModifierEffects? rift,
    ChunkWorld2D chunkWorld)
{
    /// <summary>Gets whether the player is past harming, such as on the way out of the tower.</summary>
    public bool Spares(PlayerState victim) => tower is not null && tower.IsLeavingTowerLocked(victim);

    /// <summary>A monster's blow got through: what the player rides, sails or was doing suffers for it.</summary>
    public void Lands(PlayerState victim)
    {
        this.ShakeMount(victim);
        interruption.InterruptLocked(victim);
    }

    /// <summary>A blow from elsewhere, such as lightning: as <see cref="Lands"/>, and a resting player wakes.</summary>
    public void OnHit(PlayerState state)
    {
        this.ShakeMount(state);
        rest.WakeLocked(state);
        interruption.InterruptLocked(state);
    }

    /// <summary>A monster's attack dealt <paramref name="dealt"/> damage.</summary>
    public void Struck(Entity attacker, float dealt) => rift?.MonsterHit(attacker, dealt);

    // Wears the boat and unsaddles.
    private void ShakeMount(PlayerState state)
    {
        if (boats.IsAboardLocked(state))
        {
            boats.WearBoatLocked(state, chunkWorld.WaterRules.BoatWearPerHit);
        }

        mounts.UnsaddleOnHitLocked(state);
    }
}
