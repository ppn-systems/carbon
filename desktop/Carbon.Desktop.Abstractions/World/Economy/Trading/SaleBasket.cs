// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Abstractions.World.Economy.Trading;

/// <summary>
/// The sell side of the merchant's window: whole bag slots set aside, at most what each holds. It warns before a forged
/// piece or a favourite is sold. Staging only reserves units in the UI; nothing reaches the server until <see cref="Press"/>.
/// Main thread only.
/// </summary>
public sealed class SaleBasket
{
    /// <summary>Most lines (one per bag slot).</summary>
    public const int MaxLines = PlayerInventoryLayout.BagLimit;

    private readonly StagedLines<(long Total, int Lines)> _staged = new(MaxLines);
    private readonly PricedStock _priced;

    internal SaleBasket(PricedStock priced, Func<uint, bool>? isFavorite)
    {
        _priced = priced;
        this.Warnings = new SaleWarnings(_staged, isFavorite);
    }

    /// <summary>Gets the lines.</summary>
    public IReadOnlyList<TradeBasketLine> Lines => _staged.Lines;

    /// <summary>Gets the gold the lines would fetch.</summary>
    public long Total => _staged.Total;

    /// <summary>Gets whether a committed sale is waiting for the server's answer.</summary>
    public bool IsPending => _staged.IsPending;

    /// <summary>Gets whether a price moved since the player last confirmed (the next Sell re-confirms).</summary>
    public bool PricesChanged => _staged.PricesChanged;

    /// <summary>Gets the first line the window shows (it may exceed the last page after lines leave).</summary>
    public int Scroll { get; private set; }

    /// <summary>Gets what a press warns about first.</summary>
    public SaleWarnings Warnings { get; }

    /// <summary>Gets the units of <paramref name="bagSlot"/> set aside.</summary>
    public int ReservedAt(int bagSlot) => _staged.QuantityAt(bagSlot);

    /// <summary>
    /// Moves units of a bag item here (a click or a drop): one unit, or every unit not yet set aside when
    /// <paramref name="wholeStack"/>. Equipment, empty slots and items the trader does not buy are refused.
    /// </summary>
    public bool AddFromBag(int bagSlot, in ItemSlot slot, TraderView trader, bool wholeStack)
    {
        ArgumentNullException.ThrowIfNull(trader);
        if (this.IsPending || (uint)bagSlot >= PlayerInventoryLayout.BagLimit || slot.IsEmpty)
        {
            return false;
        }

        int price = trader.SellPriceOf(slot.ItemId);
        int index = _staged.IndexOf(bagSlot);
        int staged = _staged.QuantityAt(bagSlot);
        int free = slot.Quantity - staged;
        if (price <= 0 || free <= 0 || (index < 0 && _staged.IsFull))
        {
            return false;
        }

        _priced.Remember(trader);
        TradeBasketLine line = new(bagSlot, slot.ItemId, staged + (wholeStack ? free : 1), price, slot.UpgradeLevel, HasExtras(in slot));
        _staged.Put(index, line);
        this.Warnings.Staged(in line);
        return true;
    }

    /// <summary>
    /// Stages every raw material the trader buys from the backpack, whole stacks; the hotbar is left alone, and favourites
    /// stay in the bag.
    /// </summary>
    /// <returns>The number of stacks newly staged or topped up.</returns>
    public int AddRawMaterials(ReadOnlySpan<ItemSlot> bag, TraderView trader, ItemRules rules)
    {
        ArgumentNullException.ThrowIfNull(trader);
        ArgumentNullException.ThrowIfNull(rules);
        int added = 0;
        int end = Math.Min(bag.Length, PlayerInventoryLayout.BagLimit);
        for (int i = PlayerInventoryLayout.HotbarCount; i < end; i++)
        {
            if (!bag[i].IsEmpty &&
                !this.Warnings.IsFavorite(bag[i].ItemId) &&
                rules.ItemCatalog.TryGet(bag[i].ItemId, out ItemCatalogEntry? entry) &&
                RawMaterial.Includes(entry) &&
                this.AddFromBag(i, bag[i], trader, wholeStack: true))
            {
                added++;
            }
        }

        return added;
    }

    /// <summary>Changes a line by <paramref name="delta"/> units, within <c>0..</c> the slot's units (0 returns it).</summary>
    public bool Adjust(int lineIndex, int delta, in ItemSlot slot)
    {
        if (this.IsPending || (uint)lineIndex >= (uint)_staged.Count)
        {
            return false;
        }

        TradeBasketLine line = _staged[lineIndex];
        int quantity = Math.Min(line.Quantity + delta, slot.ItemId == line.ItemId ? slot.Quantity : 0);
        if (quantity <= 0)
        {
            _staged.RemoveAt(lineIndex);
        }
        else
        {
            _staged.Put(lineIndex, line with { Quantity = quantity });
        }

        return true;
    }

    /// <summary>Moves the shown lines by <paramref name="delta"/>, keeping a full page of <paramref name="visible"/>.</summary>
    public void ScrollBy(int delta, int visible)
    {
        // Lines removed since the last scroll leave the stored value past the last page.
        int last = Math.Max(0, _staged.Count - visible);
        this.Scroll = Math.Clamp(Math.Clamp(this.Scroll, 0, last) + delta, 0, last);
    }

    /// <summary>Returns every line (the sale's Clear); the bag never changed.</summary>
    public void Clear()
    {
        if (!this.IsPending)
        {
            this.Reset();
        }
    }

    /// <summary>
    /// Commits the sale: re-confirms changed prices, a forged piece or a favourite first, then sends every line and the
    /// total the player saw as one batch.
    /// </summary>
    /// <param name="session">Trader session.</param>
    /// <param name="traderNetworkId">The trader.</param>
    /// <param name="now">Monotonic seconds; a double click on a question does not answer it.</param>
    public TradeBasketStep Press(ITraderSession session, ulong traderNetworkId, double now)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (_staged.Held(this.Warnings.Subject(), now) is { } held)
        {
            return held;
        }

        bool enhanced = this.Warnings.NeedsEnhancedConfirm;
        bool favorite = this.Warnings.NeedsFavoriteConfirm;
        if (enhanced || favorite)
        {
            this.Warnings.Answered(favorite);
            _staged.Ask(this.Warnings.Subject(), now);
            return favorite ? TradeBasketStep.ConfirmFavorite : TradeBasketStep.ConfirmEnhanced;
        }

        return _staged.Committed(session.TrySellBatch(traderNetworkId, _staged.Span, this.Total));
    }

    internal void Apply(in TradeBatchReply reply)
    {
        if (_staged.Answer(in reply))
        {
            this.Warnings.ForgetEnhanced();
        }
    }

    internal void Reprice(TraderView trader)
    {
        for (int i = _staged.Count - 1; i >= 0; i--)
        {
            TradeBasketLine line = _staged[i];
            int price = trader.SellPriceOf(line.ItemId);
            if (price == line.UnitPrice)
            {
                continue;
            }

            _staged.MarkPricesChanged();
            if (price <= 0)
            {
                _staged.RemoveAt(i);
            }
            else
            {
                _staged.Put(i, line with { UnitPrice = price });
            }
        }
    }

    // Drops what the bag no longer holds.
    internal void Follow(ReadOnlySpan<ItemSlot> bag)
    {
        for (int i = _staged.Count - 1; i >= 0; i--)
        {
            TradeBasketLine line = _staged[i];
            ItemSlot slot = (uint)line.Slot < (uint)bag.Length ? bag[line.Slot] : ItemSlot.Empty;
            if (slot.IsEmpty || slot.ItemId != line.ItemId)
            {
                _staged.RemoveAt(i);
                continue;
            }

            TradeBasketLine current = line with
            {
                Quantity = Math.Min(line.Quantity, slot.Quantity),
                UpgradeLevel = slot.UpgradeLevel,
                HasExtras = HasExtras(in slot),
            };

            // Another piece of the same item moved into the slot, or this one was enhanced while staged.
            if (current.IsEnhanced && (current.UpgradeLevel != line.UpgradeLevel || current.HasExtras != line.HasExtras))
            {
                this.Warnings.ForgetEnhanced();
            }

            _staged.Put(i, current);
        }
    }

    internal void Reset()
    {
        _staged.Reset();
        this.Scroll = 0;
        this.Warnings.Reset();
    }

    private static bool HasExtras(in ItemSlot slot) => slot.Enchantments.Count > 0 || !slot.Sockets.IsEmpty;
}
