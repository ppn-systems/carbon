// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Config;
using Carbon.Primitives.Time;

namespace Carbon.Economy.Loot;

/// <summary>Who may pick up a kill's loot, and for how long it stays on the ground.</summary>
/// <param name="OwnerCharacterId">Character that alone may pick it up while protected (<see cref="Guid.Empty"/> = anyone).</param>
/// <param name="OwnerNetworkId">The owner's player network id at the kill; replicated while the owner is offline.</param>
/// <param name="ProtectedUntilTick">First tick at which anyone may pick it up.</param>
/// <param name="LifetimeTicks">Ticks the loot lies on the ground (renewed after a partial pickup).</param>
public readonly record struct LootClaim(Guid OwnerCharacterId, ulong OwnerNetworkId, ulong ProtectedUntilTick, ulong LifetimeTicks)
{
    /// <summary>Gets a value indicating whether a kill left this (a fetching pet takes nothing else); set by <see cref="ForKill"/> alone.</summary>
    public bool IsKillLoot { get; private init; }

    /// <summary>No claim: anyone may take it, for <paramref name="lifetimeTicks"/> ticks.</summary>
    public static LootClaim ForAnyone(ulong lifetimeTicks) => new(Guid.Empty, 0UL, 0UL, lifetimeTicks);

    /// <summary>The claim on what a kill leaves (ADR-019 D3): every drop of a kill is made with it.</summary>
    public static LootClaim ForKill(GroundLootConfig rules, Guid ownerCharacterId, ulong ownerNetworkId, ulong currentTick, ushort tickRate) =>
        FromRules(rules, ownerCharacterId, ownerNetworkId, currentTick, tickRate) with { IsKillLoot = true };

    /// <summary>The claim on a reward the bag has no room for: its owner's for as long as it lies there.</summary>
    public static LootClaim ForReward(GroundLootConfig rules, Guid ownerCharacterId, ulong ownerNetworkId, ulong currentTick, ushort tickRate)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ulong lifetime = rules.LifetimeTicks(tickRate);
        return new LootClaim(ownerCharacterId, ownerNetworkId, currentTick + lifetime, lifetime);
    }

    /// <summary>Builds a claim from server <c>groundLoot</c> config.</summary>
    public static LootClaim FromRules(
        GroundLootConfig rules,
        Guid ownerCharacterId,
        ulong ownerNetworkId,
        ulong currentTick,
        ushort tickRate,
        bool clearOwnerWhenUnprotected = true)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return Create(
            rules.OwnerProtectionSeconds,
            rules.KillLootLifetimeSeconds,
            ownerCharacterId,
            ownerNetworkId,
            currentTick,
            tickRate,
            clearOwnerWhenUnprotected);
    }

    /// <summary>Builds a claim from explicit protection and lifetime seconds.</summary>
    public static LootClaim Create(
        int ownerProtectionSeconds,
        int lifetimeSeconds,
        Guid ownerCharacterId,
        ulong ownerNetworkId,
        ulong currentTick,
        ushort tickRate,
        bool clearOwnerWhenUnprotected = true)
    {
        ulong protectionTicks = SimulationTicks.Whole((ulong)Math.Max(0, ownerProtectionSeconds), tickRate);
        ulong lifetimeTicks = SimulationTicks.Whole((ulong)Math.Max(1, lifetimeSeconds), Math.Max((ushort)1, tickRate));
        return clearOwnerWhenUnprotected && protectionTicks == 0UL
            ? new LootClaim(Guid.Empty, 0UL, currentTick, lifetimeTicks)
            : new LootClaim(ownerCharacterId, ownerNetworkId, currentTick + protectionTicks, lifetimeTicks);
    }
}
