// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Boats;
using Carbon.Application.World.Core;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Mounts;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Combat.Damage;

/// <summary>What a blow that lands on a player calls off or wears. Call under the world lock.</summary>
internal sealed class BlowToll(
    DuelService duels,
    EquipmentWearService wear,
    IWorldClock clock,
    BoatService boats,
    MountUnsaddling mounts,
    BlowInterruption interruption,
    ChunkWorld2D chunkWorld)
{
    /// <summary>A monster's blow got through: the duel is off, the armour wears and the player is shaken.</summary>
    public void ChargeLocked(PlayerState victim)
    {
        // ADR-084 D8: restore first, then the monster's hit counts in full.
        duels.CancelLocked(victim);
        victim.LastCombatDamageTick = clock.CurrentTick;
        victim.IsStatsDirty = true;
        wear.WearArmor(victim, 0.5f);
        this.ShakeLocked(victim);
    }

    /// <summary>
    /// What the player rides, sails or was doing suffers, and a resting player wakes. All that a blow from elsewhere, such
    /// as lightning, costs.
    /// </summary>
    public void ShakeLocked(PlayerState victim)
    {
        if (boats.IsAboardLocked(victim))
        {
            boats.WearBoatLocked(victim, chunkWorld.Water.Rules.BoatWearPerHit);
        }

        mounts.UnsaddleOnHitLocked(victim);
        interruption.InterruptLocked(victim);
    }
}
