// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Items;
using Carbon.Economy.Trading;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>
/// The finishing swap of a confirmed trade: both offers change hands or nothing does, each player is sent what changed in
/// their bag and wallet, and the audit line is written. Call under the world lock.
/// </summary>
/// <param name="tables">The tables as they are when read.</param>
/// <param name="outbound">Outbound tick buffer.</param>
/// <param name="onTraded">Called for each player after a swap changed their bag and wallet (stats, saving, broadcast).</param>
/// <param name="logger">Audit log.</param>
internal sealed class PlayerTradeSwap(WorldTables tables, OutboundTickBuffer outbound, Action<PlayerState> onTraded, ILogger logger)
{
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _modified = new(16);
    private ItemSlot[] _beforeA = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private ItemSlot[] _beforeB = new ItemSlot[PlayerInventoryLayout.TotalCapacity];

    /// <summary>Swaps the offers of <paramref name="trade"/> between its two players.</summary>
    /// <returns><see cref="PlayerTradeResult.Completed"/>, or why nothing moved.</returns>
    public PlayerTradeResult Run(ActivePlayerTrade trade, PlayerState a, PlayerState b, ulong now)
    {
        TradeOffer offerA = trade.Agreement.OfferOf(0);
        TradeOffer offerB = trade.Agreement.OfferOf(1);
        Span<ItemSlot> beforeA = Scratch(a.Inventory, ref _beforeA);
        Span<ItemSlot> beforeB = Scratch(b.Inventory, ref _beforeB);
        PlayerTradeExchangeSide sideA = new(a.Inventory, a.Wallet, a.Session.PlayerNetworkId, offerA.Lines, offerA.Gold);
        PlayerTradeExchangeSide sideB = new(b.Inventory, b.Wallet, b.Session.PlayerNetworkId, offerB.Lines, offerB.Gold);
        switch (PlayerTradeExchange.Swap(in sideA, in sideB, beforeA, beforeB, tables.ItemRules, now))
        {
            case PlayerTradeExchangeResult.OfferChanged:
                return PlayerTradeResult.OfferChanged;
            case PlayerTradeExchangeResult.GoldLimit:
                return PlayerTradeResult.GoldLimit;
            case PlayerTradeExchangeResult.NoSpace:
                return PlayerTradeResult.NoSpace;
            case PlayerTradeExchangeResult.Done:
            default:
                this.Publish(a, beforeA, offerA.Gold != 0 || offerB.Gold != 0);
                this.Publish(b, beforeB, offerA.Gold != 0 || offerB.Gold != 0);
                this.Audit(trade, a, b);
                return PlayerTradeResult.Completed;
        }
    }

    private static Span<ItemSlot> Scratch(InventoryContainer bag, ref ItemSlot[] scratch)
    {
        if (scratch.Length < bag.Capacity)
        {
            scratch = new ItemSlot[bag.Capacity];
        }

        return scratch.AsSpan(0, bag.Capacity);
    }

    private static string Describe(TradeOffer offer)
    {
        if (offer.Lines.Count == 0)
        {
            return string.Empty;
        }

        StringBuilder text = new();
        for (int i = 0; i < offer.Lines.Count; i++)
        {
            ItemSlot item = offer.Lines[i].Item;
            _ = text.Append(i == 0 ? string.Empty : ", ")
                .Append(CultureInfo.InvariantCulture, $"{item.ItemId}x{item.Quantity}");
            if (item.UpgradeLevel > 0)
            {
                _ = text.Append(CultureInfo.InvariantCulture, $"+{item.UpgradeLevel}");
            }

            if (!item.Enchantments.IsEmpty)
            {
                _ = text.Append(CultureInfo.InvariantCulture, $" e{item.Enchantments.PackedLines:X}");
            }

            if (!item.Sockets.IsEmpty)
            {
                _ = text.Append(CultureInfo.InvariantCulture, $" g{item.Sockets.Packed:X}");
            }
        }

        return text.ToString();
    }

    private void Publish(PlayerState state, ReadOnlySpan<ItemSlot> before, bool walletChanged)
    {
        ulong connectionId = state.Session.ConnectionId;
        _modified.Clear();
        InventorySlotRules.CollectModifiedSlots(before, state.Inventory.Slots, _modified);
        for (int i = 0; i < _modified.Count; i++)
        {
            outbound.Pending.SlotChanges.Add(new OutboundSlotChange(connectionId, _modified[i].SlotIndex, _modified[i].Slot));
        }

        if (walletChanged)
        {
            outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(connectionId, state.Wallet.Gold, state.Wallet.Diamonds, state.Wallet.Sequence));
        }

        onTraded(state);
    }

    private void Audit(ActivePlayerTrade trade, PlayerState a, PlayerState b)
    {
        if (!logger.IsEnabled(LogLevel.Information))
        {
            return;
        }

        TradeOffer offerA = trade.Agreement.OfferOf(0);
        TradeOffer offerB = trade.Agreement.OfferOf(1);
        logger.LogInformation(
            "Trade {TradeId} completed: {NameA} ({CharacterA}) gave {GoldA} gold and [{ItemsA}]; {NameB} ({CharacterB}) gave {GoldB} gold and [{ItemsB}].",
            trade.Id,
            a.Session.CharacterName,
            a.Session.CharacterId,
            offerA.Gold,
            Describe(offerA),
            b.Session.CharacterName,
            b.Session.CharacterId,
            offerB.Gold,
            Describe(offerB));
    }
}
