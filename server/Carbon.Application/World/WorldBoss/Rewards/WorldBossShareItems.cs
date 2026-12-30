// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Economy.Loot;
using Carbon.Economy.WorldBoss;
using Carbon.Items.Containers;

namespace Carbon.Application.World.WorldBoss.Rewards;

/// <summary>Hands over the items of a share. Call under the world lock.</summary>
internal sealed class WorldBossShareItems(
    RewardDelivery delivery, GroundLootService groundLoot, WorldTables tables, IWorldClock clock, ushort tickRate)
{
    /// <summary>Returns how many slots of the bag changed.</summary>
    public int GiveLocked(PlayerState state, Vector2 feet, Guid characterId, in WorldBossReward reward)
    {
        LootClaim owner = LootClaim.ForReward(
            tables.GroundLoot, characterId, state.Session.PlayerNetworkId, clock.CurrentTick, tickRate);
        Span<ItemSlot> items =
        [
            this.Stack(reward.MaterialId, reward.MaterialCount),
            this.Stack(reward.BossMaterialId, 1),
            this.Stack(reward.SignatureId, 1),
        ];
        Span<ItemSlot> rest = stackalloc ItemSlot[3];
        int changedSlots = delivery.GiveWhatFits(state, items, rest);

        // What the bag cannot hold drops at the owner's feet and stays the owner's.
        for (int i = 0; i < rest.Length; i++)
        {
            if (!rest[i].IsEmpty)
            {
                groundLoot.SpawnClaimed(feet, in rest[i], in owner);
            }
        }

        return changedSlots;
    }

    // No stack for a prize the roll did not give.
    private ItemSlot Stack(uint itemId, int quantity) =>
        itemId == 0U || quantity <= 0 ? ItemSlot.Empty : tables.ItemRules.FreshStack(itemId, quantity);
}
