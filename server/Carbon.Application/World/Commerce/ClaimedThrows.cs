// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Application.World.Core;
using Carbon.Application.World.Loot;
using Carbon.Economy.Config;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Commerce;

/// <summary>
/// Throws and lays stacks and piles that are somebody's (ADR-019): the claim a kill, a death or a catch gives, and the
/// way onto the ground. Call under the world lock.
/// </summary>
internal sealed class ClaimedThrows(GroundLootService groundLoot, WorldTables tables, IWorldClock clock, ushort tickRate)
{
    /// <summary>The claim of a kill made now: owner protection and ground lifetime of <c>economy.json</c> <c>groundLoot</c>.</summary>
    public LootClaim ClaimOfKill(ConnectedPlayerSession owner) =>
        LootClaim.ForKill(tables.GroundLoot, owner.CharacterId, owner.PlayerNetworkId, clock.CurrentTick, tickRate);

    /// <summary>The claim on a catch made now (ADR-083 D7): reserved like kill loot, but no kill left it.</summary>
    public LootClaim ClaimOfCatch(ConnectedPlayerSession fisher) =>
        LootClaim.FromRules(tables.GroundLoot, fisher.CharacterId, fisher.PlayerNetworkId, clock.CurrentTick, tickRate);

    /// <summary>The claim of the piles of a death that happens now (ADR-031).</summary>
    public LootClaim ClaimOfDeath(DeathPenaltyConfig rules, ConnectedPlayerSession victim)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return LootClaim.Create(
            rules.OwnerProtectionSeconds,
            rules.LootLifetimeSeconds,
            victim.CharacterId,
            victim.PlayerNetworkId,
            clock.CurrentTick,
            tickRate);
    }

    /// <summary>Throws a stack <paramref name="toss"/> from <paramref name="from"/>.</summary>
    public void Stack(Vector2 from, Vector2 toss, in ItemSlot item, in LootClaim claim) =>
        groundLoot.SpawnThrown(from, toss, in item, in claim);

    /// <summary>Lays a stack down at <paramref name="at"/>.</summary>
    public void Lay(Vector2 at, in ItemSlot item, in LootClaim claim) => groundLoot.SpawnClaimed(at, in item, in claim);

    /// <summary>Throws a pile of gold or diamonds <paramref name="toss"/> from <paramref name="from"/>.</summary>
    public void Pile(
        Vector2 from, Vector2 toss, CurrencyKind currency, long amount, in LootClaim claim, CurrencyReason reason = CurrencyReason.MonsterLoot) =>
        groundLoot.SpawnCurrency(from, toss, currency, amount, in claim, reason);
}
