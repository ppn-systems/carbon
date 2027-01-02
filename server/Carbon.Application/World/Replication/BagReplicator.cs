// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Bags;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication.Messages.Inventory;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Replication;

/// <summary>
/// Tells a player what changed in their bag and their purse: one message per changed slot and one for the balances, staged
/// into the buffer of the tick. No other class makes these messages. Call under the world lock. It allocates nothing.
/// </summary>
internal sealed class BagReplicator(OutboundTickBuffer outbound) : IBagUpdates
{
    /// <summary>Stages each slot that differs from <paramref name="before"/>, the copy taken before the change.</summary>
    /// <returns>How many slots changed.</returns>
    public int Stage(PlayerState player, ReadOnlySpan<ItemSlot> before)
    {
        ArgumentNullException.ThrowIfNull(player);
        ReadOnlySpan<ItemSlot> after = player.Inventory.Slots;
        int changed = 0;
        for (int i = 0; i < after.Length; i++)
        {
            if (before[i] != after[i])
            {
                this.StageSlot(player, (ushort)i);
                changed++;
            }
        }

        return changed;
    }

    /// <summary>Stages what <paramref name="slot"/> holds now, changed or not.</summary>
    public void StageSlot(PlayerState player, ushort slot)
    {
        ArgumentNullException.ThrowIfNull(player);
        outbound.Pending.SlotChanges.Add(new OutboundSlotChange(player.Session.ConnectionId, slot, player.Inventory.GetSlot(slot)));
    }

    /// <summary>Stages what an opened bag gave the player; the arrays are the sink's to keep (ADR-230 D7).</summary>
    public void StageBagOpened(PlayerState player, ushort bagItemId, ItemBagDropWire[] drops, ushort[] passing)
    {
        ArgumentNullException.ThrowIfNull(player);
        outbound.Pending.BagOpenings.Add(new OutboundBagOpened(player.Session.ConnectionId, bagItemId, drops, passing));
    }

    /// <summary>Stages the balances of the purse as they are now.</summary>
    public void StageWallet(PlayerState player)
    {
        ArgumentNullException.ThrowIfNull(player);
        outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(
            player.Session.ConnectionId, player.Wallet.Gold, player.Wallet.Diamonds, player.Wallet.Sequence));
    }
}
