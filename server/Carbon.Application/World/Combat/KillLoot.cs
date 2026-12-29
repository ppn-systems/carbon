// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Core;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Items.Containers;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Combat;

/// <summary>
/// What falls where a monster dies: its table, the bonus rolls and what a kill leaves besides. Deterministic per
/// (gameplay secret, tick, victim), ADR-026. Call under the world lock.
/// </summary>
internal sealed class KillLoot(
    IGameplayEntropy entropy,
    IWorldClock clock,
    WorldTables tables,
    ClaimedThrows throws,
    DerivedStats derived,
    BonusLootRolls bonus,
    KillSpoils spoils)
{
    /// <summary>Most item stacks one kill can drop.</summary>
    public const int MaxStacksPerKill = 16;

    /// <summary>Drops what <paramref name="killer"/> and the others of <paramref name="share"/> earned by this death.</summary>
    public void DropLocked(PlayerState killer, PartyShare share, ulong monsterNetworkId, in NpcActorProfile meta, Vector2 position)
    {
        int killerStage = derived.Config.StagePower.GetEquivalentStage(killer.Power);
        if (this.TryRollLocked(killer, meta.LootTableId, meta.Level, monsterNetworkId, position, killerStage, share))
        {
            int bonusRolls = bonus.For(meta.Rank);
            for (int r = 0; r < bonusRolls; r++)
            {
                _ = this.TryRollLocked(killer, meta.LootTableId, meta.Level, monsterNetworkId, position, killerStage, share, bonusRoll: r + 1);
            }
        }

        spoils.DropLocked(killer, killerStage, share, monsterNetworkId, in meta, position);
    }

    /// <summary>
    /// Rolls the loot table of a killed monster once and drops everything near the corpse: the item stacks and one pile
    /// each of gold and diamonds, reserved for <paramref name="killer"/> (ADR-019). <paramref name="position"/> is the
    /// body; a <paramref name="bonusRoll"/> bursts out beside it.
    /// </summary>
    /// <returns><see langword="false"/> when no economy or table applies.</returns>
    public bool TryRollLocked(
        PlayerState killer,
        string? tableId,
        ushort monsterLevel,
        ulong victimNetworkId,
        Vector2 position,
        int killerStage = 1,
        PartyShare? share = null,
        int bonusRoll = 0)
    {
        ArgumentNullException.ThrowIfNull(killer);
        if (tables.Loot is not { } catalog || tableId is null || !catalog.TryGet(tableId, out LootTable? table))
        {
            return false;
        }

        ulong tick = clock.CurrentTick;
        LootContext context = new(monsterLevel, killerStage, IsElite: table.IsElite, IsBoss: table.IsBoss, IsBonusRoll: bonusRoll > 0);
        DeterministicRandom random = LootRoller.CreateRandom(entropy.KeyAt(tick), tick, victimNetworkId, bonusRoll);
        LootPityState pity = killer.LootPity;
        Span<LootDrop> drops = stackalloc LootDrop[MaxStacksPerKill];
        LootRollOutcome result = LootRoller.Roll(table, context, ref random, ref pity, drops);
        killer.LootPity = pity;

        LootClaim claim = throws.ClaimOfKill(killer.Session);
        int burstIndex = bonusRoll - 1;
        Vector2 burst = bonusRoll > 0 ? new((burstIndex - 0.5f) * 14f, burstIndex % 2 == 0 ? 10f : -10f) : default;
        for (int i = 0; i < result.ItemCount; i++)
        {
            ItemSlot stack = tables.ItemRules.FreshStack(drops[i].ItemId, drops[i].Quantity);
            Vector2 offset = new(((i % 4) - 1.5f) * 10f, i / 4 * 8f);
            // ADR-101 D5: a party's item drops go to the members near the kill in turn; the piles stay the killer's.
            LootClaim owned = share is not null && share.IsShared(killer)
                ? throws.ClaimOfKill(share.NextLootOwner(killer).Session)
                : claim;
            throws.Stack(position, burst + offset, in stack, in owned);
        }

        throws.Pile(position, burst + new Vector2(-6f, -10f), CurrencyKind.Gold, result.Gold, in claim);
        throws.Pile(position, burst + new Vector2(6f, -10f), CurrencyKind.Diamond, result.Diamonds, in claim);
        return true;
    }
}
