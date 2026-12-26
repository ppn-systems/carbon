// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Items;
using Carbon.Economy.Currency;
using Carbon.Economy.Tower;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Tower;

/// <summary>A milestone's reward into the bag and the purse, whole or not at all. Call under the world lock.</summary>
internal sealed class TowerPayout(WorldTables tables, RewardDelivery delivery, ICharacterChanges characters, BagLocks bags)
{
    /// <summary>Gets whether a trade, a duel or a commit keeps the bag as it is.</summary>
    public bool IsBagLocked(ulong connectionId) => bags.IsBagLocked(connectionId);

    /// <summary>Says what would keep the reward from being paid; changes nothing.</summary>
    public TowerError Check(ulong connectionId, PlayerState state, TowerBand band) => this.Run(connectionId, state, band, commit: false);

    /// <summary>Pays the reward.</summary>
    public TowerError Pay(ulong connectionId, PlayerState state, TowerBand band) => this.Run(connectionId, state, band, commit: true);

    private TowerError Run(ulong connectionId, PlayerState state, TowerBand band, bool commit)
    {
        if (bags.IsBagLocked(connectionId))
        {
            return TowerError.BagFrozen;
        }

        if (band.Gold > 0L && !state.Wallet.CanReceive(CurrencyKind.Gold, band.Gold))
        {
            return TowerError.WalletCapReached;
        }

        Span<ItemSlot> prizes = stackalloc ItemSlot[band.Items.Count];
        for (int i = 0; i < band.Items.Count; i++)
        {
            prizes[i] = tables.ItemRules.FreshStack(band.Items[i].ItemId, band.Items[i].Count);
        }

        if (!commit)
        {
            return delivery.CanTakeAll(state, prizes) ? TowerError.None : TowerError.InventoryFull;
        }

        if (!delivery.TryGiveAll(state, prizes))
        {
            return TowerError.InventoryFull;
        }

        characters.MarkDirty(state, inventoryChanged: band.Items.Count > 0);

        // The purse was asked above, so this pays.
        if (band.Gold > 0L && delivery.TryPay(state, band.Gold, 0L, CurrencyReason.Tower))
        {
            state.IsPersistenceDirty = true;
        }

        return TowerError.None;
    }
}
