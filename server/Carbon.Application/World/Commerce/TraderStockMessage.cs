// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using System;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Economy;
using Carbon.Economy.Trading;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Commerce;

/// <summary>
/// What a player sees of a trader (ADR-025): the offers, what the trader pays for the bag and the clock, written into the
/// outbound tick buffer. Call under the world lock.
/// </summary>
internal sealed class TraderStockMessage
{
    private readonly TraderBook _book;
    private readonly OutboundTickBuffer _outbound;
    private readonly TimeProvider _time;
    private readonly Func<ulong, int> _stageOf;

    public TraderStockMessage(TraderBook book, OutboundTickBuffer outbound, TimeProvider time, Func<ulong, int> stageOf)
    {
        _book = book ?? throw new ArgumentNullException(nameof(book));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _stageOf = stageOf ?? throw new ArgumentNullException(nameof(stageOf));
    }

    /// <summary>Maps a profile id to its wire kind.</summary>
    public static TraderKind KindOf(string? profileId) => profileId switch
    {
        TraderProfiles.Merchant => TraderKind.Merchant,
        TraderProfiles.General => TraderKind.General,
        TraderProfiles.Blacksmith => TraderKind.Blacksmith,
        TraderProfiles.OreBroker => TraderKind.OreBroker,
        TraderProfiles.Provisioner => TraderKind.Provisioner,
        TraderProfiles.ScrollMerchant => TraderKind.ScrollMerchant,
        // None is the wandering trader alone: the window hides its sell side. An unknown (modded) profile trades as a general store.
        TraderProfiles.Wanderer => TraderKind.None,
        _ => TraderKind.General,
    };

    /// <summary>Gets the stage the price bands read, the same for the quote and the purchase.</summary>
    public ushort PriceStage(in TraderAtCounter counter) =>
        (ushort)Math.Clamp(_stageOf(counter.Player.Power), 1, counter.Economy.Config.MaxLevel);

    /// <summary>Queues the trader's stock as it is now for the player at the counter.</summary>
    public OpStatus Queue(in TraderAtCounter counter)
    {
        GameEconomy economy = counter.Economy;
        TraderIdentity trader = counter.Trader;
        Span<TraderOffer> offers = stackalloc TraderOffer[TraderCatalog.MaxSlots];
        int count = _book.GetOffers(
            economy.Traders!,
            economy.Prices,
            trader,
            _time.GetUtcNow().ToUnixTimeSeconds(),
            this.PriceStage(in counter),
            offers,
            out long epoch,
            out int secondsToRestock);

        // The wandering trader counts down to departure, not to the next window.
        if (counter.DepartsAtUnixSeconds != 0L)
        {
            secondsToRestock = (int)Math.Max(1L, counter.DepartsAtUnixSeconds - _time.GetUtcNow().ToUnixTimeSeconds());
        }

        if (count < 0 || !economy.Traders!.TryGet(trader.ProfileId, out TraderProfile profile))
        {
            return OpStatus.NotFound;
        }

        OutboundBatch pending = _outbound.Pending;
        int offerOffset = pending.TraderItemIds.Count;
        for (int i = 0; i < count; i++)
        {
            pending.TraderItemIds.Add((ushort)offers[i].ItemId);
            pending.TraderUnitPrices.Add((int)Math.Min(int.MaxValue, offers[i].UnitPrice));
            pending.TraderStocked.Add((ushort)Math.Min(ushort.MaxValue, offers[i].Stocked));
            pending.TraderRemaining.Add((ushort)Math.Min(ushort.MaxValue, offers[i].Remaining));
        }

        int sellOffset = pending.TraderSellItemIds.Count;
        this.QuoteBag(counter.Player.Inventory.Slots, economy, profile);
        int sellCount = pending.TraderSellItemIds.Count - sellOffset;

        // A blacksmith repairs (ADR-028). The window prices a repair from the synced repair.json.
        bool canRepair = trader.ProfileId == TraderProfiles.Blacksmith;

        pending.TraderStocks.Add(new OutboundTraderStock(
            counter.Player.Session.ConnectionId,
            counter.NetworkId,
            KindOf(trader.ProfileId),
            epoch,
            secondsToRestock,
            offerOffset,
            count,
            sellOffset,
            sellCount,
            canRepair,
            (byte)profile.Currency));
        return OpStatus.Ok;
    }

    // What the trader pays for each distinct item in the player's bag that its specialty accepts.
    private void QuoteBag(ReadOnlySpan<ItemSlot> slots, GameEconomy economy, TraderProfile profile)
    {
        OutboundBatch pending = _outbound.Pending;
        int sellOffset = pending.TraderSellItemIds.Count;
        for (int i = 0; i < Math.Min(PlayerInventoryLayout.BagLimit, slots.Length); i++)
        {
            ItemSlot slot = slots[i];
            long price = slot.IsEmpty ? 0 : economy.Prices.GetSellPrice(slot.ItemId, profile);
            if (price <= 0)
            {
                continue;
            }

            ushort itemId = (ushort)slot.ItemId;
            if (!pending.TraderSellItemIds.SpanSlice(sellOffset, pending.TraderSellItemIds.Count - sellOffset).Contains(itemId))
            {
                pending.TraderSellItemIds.Add(itemId);
                pending.TraderSellPrices.Add((int)Math.Min(int.MaxValue, price));
            }
        }
    }
}
