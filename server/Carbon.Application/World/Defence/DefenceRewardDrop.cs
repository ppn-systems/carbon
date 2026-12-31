// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Combat.Kills;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Items.Containers;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Defence;

/// <summary>Bursts the reward of a won base defence battle out of the guard post (ADR-096 D6). Call under the world lock.</summary>
internal sealed class DefenceRewardDrop(IGameplayEntropy entropy, IWorldClock clock, WorldTables tables, ClaimedThrows throws)
{
    /// <summary>Loot table of a won base defence battle (server-only, <c>loot.json</c>).</summary>
    public const string TableId = "defence_reward";

    /// <summary>
    /// Rolls <see cref="TableId"/> at the battle's level and drops it for <paramref name="claimant"/>, its gold booked as
    /// <see cref="CurrencyReason.Defence"/>.
    /// </summary>
    public void Drop(PlayerState claimant, int level, ulong sourceId, Vector2 position)
    {
        ArgumentNullException.ThrowIfNull(claimant);
        if (tables.Loot is not { } catalog || !catalog.TryGet(TableId, out LootTable? table))
        {
            return;
        }

        ulong tick = clock.CurrentTick;
        ushort sourceLevel = (ushort)Math.Clamp(level, 1, ushort.MaxValue);
        LootContext context = new(sourceLevel, sourceLevel, IsElite: true); // Gold is certain, not a per-kill chance.
        DeterministicRandom random = LootRoller.CreateRandom(entropy.KeyAt(tick), tick, sourceId);
        LootPityState pity = default;
        Span<LootDrop> drops = stackalloc LootDrop[KillLoot.MaxStacksPerKill];
        LootRollOutcome result = LootRoller.Roll(table, context, ref random, ref pity, drops);
        LootClaim claim = throws.ClaimOfKill(claimant.Session);
        for (int i = 0; i < result.ItemCount; i++)
        {
            ItemSlot stack = tables.ItemRules.FreshStack(drops[i].ItemId, drops[i].Quantity);
            throws.Stack(position, new Vector2(((i % 4) - 1.5f) * 14f, 14f + (i / 4 * 10f)), in stack, in claim);
        }

        throws.Pile(position, new Vector2(0f, -14f), CurrencyKind.Gold, result.Gold, in claim, CurrencyReason.Defence);
    }
}
