// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Abstractions.World.Trading;

/// <summary>
/// The trade window's staged trades (ADR-025 D18): a sell basket of bag lines and a buy cart of stock lines. Staging
/// only reserves units in the UI; nothing reaches the server until <see cref="PressSell"/> or <see cref="PressBuy"/>
/// sends the whole side as one all-or-nothing batch. Prices come from the server's last <see cref="TraderView"/>; when a
/// later one changes what a staged line costs, the next press re-confirms instead of sending (D21). Main thread only.
/// </summary>
/// <param name="isFavorite">Gets whether an item id is a favourite: left out of bulk adds, and asked about before a sale.</param>
public sealed class TradeBasket(Func<uint, bool>? isFavorite = null)
{
    /// <summary>Most basket lines (one per bag slot).</summary>
    public const int MaxSellLines = PlayerInventoryLayout.BagLimit;

    /// <summary>Most cart lines (one per stock slot; the server's <c>TraderCatalog.MaxSlots</c>).</summary>
    public const int MaxBuyLines = 16;

    private readonly List<TradeBasketLine> _sell = new(MaxSellLines);
    private readonly List<TradeBasketLine> _buy = new(MaxBuyLines);
    private TraderView? _pricedBy;
    private (long Total, int Lines)? _favoriteSubject;
    private readonly AskFirst<(long Total, int Lines)> _sellAsk = new();
    private readonly AskFirst<long> _buyAsk = new();
    private (long Total, int Lines)? _enhancedSubject;

    /// <summary>Gets the sell basket lines.</summary>
    public IReadOnlyList<TradeBasketLine> SellLines => _sell;

    /// <summary>Gets the buy cart lines.</summary>
    public IReadOnlyList<TradeBasketLine> BuyLines => _buy;

    /// <summary>Gets the first basket line the window shows (it may exceed the last page after lines leave).</summary>
    public int SellScroll { get; private set; }

    /// <summary>Gets the gold the basket would fetch.</summary>
    public long SellTotal => Total(_sell);

    /// <summary>Gets the gold the cart would cost.</summary>
    public long BuyTotal => Total(_buy);

    /// <summary>Gets whether a basket price moved since the player last confirmed (the next Sell re-confirms).</summary>
    public bool SellPricesChanged { get; private set; }

    /// <summary>Gets whether the cart's prices or stock moved since the player last confirmed (the next Buy re-confirms).</summary>
    public bool BuyPricesChanged { get; private set; }

    /// <summary>Gets whether the basket holds an enhanced item whose sale the player has not confirmed yet.</summary>
    public bool SellNeedsEnhancedConfirm => HasEnhanced(_sell) && _enhancedSubject != this.SellSubject();

    /// <summary>Gets whether the basket holds a favourite whose sale the player has not confirmed yet.</summary>
    public bool SellNeedsFavoriteConfirm => this.HasFavorite() && _favoriteSubject != this.SellSubject();

    /// <summary>Gets whether a committed basket is waiting for the server's answer.</summary>
    public bool IsSellPending { get; private set; }

    /// <summary>Gets whether a committed cart is waiting for the server's answer.</summary>
    public bool IsBuyPending { get; private set; }

    /// <summary>Gets whether nothing is staged.</summary>
    internal bool IsEmpty => _sell.Count == 0 && _buy.Count == 0;

    /// <summary>Gets the units of <paramref name="bagSlot"/> set aside in the basket.</summary>
    public int ReservedAt(int bagSlot)
    {
        int index = IndexOf(_sell, bagSlot);
        return index >= 0 ? _sell[index].Quantity : 0;
    }

    /// <summary>Gets the units of stock slot <paramref name="stockSlot"/> in the cart.</summary>
    public int InCartAt(int stockSlot)
    {
        int index = IndexOf(_buy, stockSlot);
        return index >= 0 ? _buy[index].Quantity : 0;
    }

    /// <summary>
    /// Moves units of a bag item into the basket (a click or a drop): one unit, or every unit not yet set aside when
    /// <paramref name="wholeStack"/>. Equipment, empty slots and items the trader does not buy are refused.
    /// </summary>
    public bool AddFromBag(int bagSlot, in ItemSlot slot, TraderView trader, bool wholeStack)
    {
        ArgumentNullException.ThrowIfNull(trader);
        if (this.IsSellPending || (uint)bagSlot >= PlayerInventoryLayout.BagLimit || slot.IsEmpty)
        {
            return false;
        }

        int price = trader.SellPriceOf(slot.ItemId);
        int index = IndexOf(_sell, bagSlot);
        int staged = index >= 0 ? _sell[index].Quantity : 0;
        int free = slot.Quantity - staged;
        if (price <= 0 || free <= 0 || (index < 0 && _sell.Count >= MaxSellLines))
        {
            return false;
        }

        this.Remember(trader);
        TradeBasketLine line = new(bagSlot, slot.ItemId, staged + (wholeStack ? free : 1), price, slot.UpgradeLevel, HasExtras(in slot));
        if (index >= 0)
        {
            _sell[index] = line;
        }
        else
        {
            _sell.Add(line);
        }

        if (line.IsEnhanced)
        {
            _enhancedSubject = null;
        }

        if (this.IsFavorite(line.ItemId))
        {
            _favoriteSubject = null;
        }

        return true;
    }

    /// <summary>
    /// Stages every raw material the trader buys from the backpack, whole stacks; the hotbar is left alone. A raw
    /// material is a common or uncommon resource that is not a gem, scroll, token, seed or boss trophy. Favourites are
    /// left in the bag.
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
                !this.IsFavorite(bag[i].ItemId) &&
                rules.ItemCatalog.TryGet(bag[i].ItemId, out ItemCatalogEntry? entry) &&
                IsRawMaterial(entry) &&
                this.AddFromBag(i, bag[i], trader, wholeStack: true))
            {
                added++;
            }
        }

        return added;
    }

    /// <summary>Moves the basket's shown lines by <paramref name="delta"/>, keeping a full page of <paramref name="visible"/>.</summary>
    public void ScrollSell(int delta, int visible) => this.SellScroll = Scrolled(this.SellScroll, delta, _sell.Count - visible);

    // Lines removed since the last scroll leave the stored value past the last page.
    private static int Scrolled(int stored, int delta, int last) => Math.Clamp(Math.Clamp(stored, 0, Math.Max(0, last)) + delta, 0, Math.Max(0, last));

    private static bool IsRawMaterial(ItemCatalogEntry entry)
    {
        if (entry.Category != ItemCategory.Resource || entry.Rarity > ItemRarity.Uncommon)
        {
            return false;
        }

        for (int i = 0; i < entry.Tags.Count; i++)
        {
            if (entry.Tags[i] is "gem" or "enchanting" or "enhancement" or "token" or "seed" or "boss")
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Changes a basket line by <paramref name="delta"/> units, within <c>0..</c> the slot's units (0 returns it).</summary>
    public bool AdjustSell(int lineIndex, int delta, in ItemSlot slot)
    {
        if (this.IsSellPending || (uint)lineIndex >= (uint)_sell.Count)
        {
            return false;
        }

        TradeBasketLine line = _sell[lineIndex];
        int quantity = Math.Min(line.Quantity + delta, slot.ItemId == line.ItemId ? slot.Quantity : 0);
        if (quantity <= 0)
        {
            _sell.RemoveAt(lineIndex);
        }
        else
        {
            _sell[lineIndex] = line with { Quantity = quantity };
        }

        return true;
    }

    /// <summary>Adds units of a stock slot to the cart, up to the units the trader has left.</summary>
    public bool AddFromStock(int stockSlot, TraderView trader, int units)
    {
        ArgumentNullException.ThrowIfNull(trader);
        if (this.IsBuyPending || units <= 0 || (uint)stockSlot >= (uint)trader.ItemIds.Length)
        {
            return false;
        }

        int index = IndexOf(_buy, stockSlot);
        int staged = index >= 0 ? _buy[index].Quantity : 0;
        int free = trader.Remaining[stockSlot] - staged;
        if (free <= 0 || (index < 0 && _buy.Count >= MaxBuyLines))
        {
            return false;
        }

        this.Remember(trader);
        TradeBasketLine line = new(stockSlot, trader.ItemIds[stockSlot], staged + Math.Min(units, free), trader.UnitPrices[stockSlot]);
        if (index >= 0)
        {
            _buy[index] = line;
        }
        else
        {
            _buy.Add(line);
        }

        return true;
    }

    /// <summary>
    /// Changes what is in the cart of stock slot <paramref name="stockSlot"/> by <paramref name="delta"/> units, within
    /// <c>0..</c> the units left (0 removes its line).
    /// </summary>
    public bool AdjustBuy(int stockSlot, int delta, TraderView trader)
    {
        ArgumentNullException.ThrowIfNull(trader);
        int lineIndex = IndexOf(_buy, stockSlot);
        if (this.IsBuyPending || lineIndex < 0)
        {
            return false;
        }

        TradeBasketLine line = _buy[lineIndex];
        int left = (uint)line.Slot < (uint)trader.Remaining.Length ? trader.Remaining[line.Slot] : 0;
        int quantity = Math.Min(line.Quantity + delta, left);
        if (quantity <= 0)
        {
            _buy.RemoveAt(lineIndex);
        }
        else
        {
            _buy[lineIndex] = line with { Quantity = quantity };
        }

        return true;
    }

    /// <summary>Returns every basket line (the basket's Clear); the bag never changed.</summary>
    public void ClearSell()
    {
        if (!this.IsSellPending)
        {
            _sell.Clear();
            this.SellScroll = 0;
            _enhancedSubject = null;
            _favoriteSubject = null;
            _sellAsk.Reset();
            this.SellPricesChanged = false;
        }
    }

    /// <summary>Empties the cart (the cart's Clear).</summary>
    public void ClearBuy()
    {
        if (!this.IsBuyPending)
        {
            _buy.Clear();
            _buyAsk.Reset();
            this.BuyPricesChanged = false;
        }
    }

    /// <summary>Returns every staged line (Clear, closing the window, walking away). The server never saw them.</summary>
    public void Clear()
    {
        _sell.Clear();
        _buy.Clear();
        _pricedBy = null;
        this.SellScroll = 0;
        _enhancedSubject = null;
        _favoriteSubject = null;
        _sellAsk.Reset();
        _buyAsk.Reset();
        this.SellPricesChanged = false;
        this.BuyPricesChanged = false;
        this.IsSellPending = false;
        this.IsBuyPending = false;
    }

    /// <summary>
    /// Re-prices the staged lines against the server's latest stock and drops what the bag no longer holds. Call once a
    /// frame. A new stock that changes a staged price, the restock epoch, or a cart line's item flags a re-confirm.
    /// </summary>
    public void Sync(TraderView trader, ReadOnlySpan<ItemSlot> bag)
    {
        ArgumentNullException.ThrowIfNull(trader);
        if (_pricedBy is not null && !ReferenceEquals(trader, _pricedBy))
        {
            this.Reprice(trader, _pricedBy.Epoch != trader.Epoch);
        }

        _pricedBy = trader;
        for (int i = _sell.Count - 1; i >= 0; i--)
        {
            TradeBasketLine line = _sell[i];
            ItemSlot slot = (uint)line.Slot < (uint)bag.Length ? bag[line.Slot] : ItemSlot.Empty;
            if (slot.IsEmpty || slot.ItemId != line.ItemId)
            {
                _sell.RemoveAt(i);
            }
            else
            {
                TradeBasketLine current = line with
                {
                    Quantity = Math.Min(line.Quantity, slot.Quantity),
                    UpgradeLevel = slot.UpgradeLevel,
                    HasExtras = HasExtras(in slot),
                };

                // Another piece of the same item moved into the slot, or this one was enhanced while staged.
                if (current.IsEnhanced && (current.UpgradeLevel != line.UpgradeLevel || current.HasExtras != line.HasExtras))
                {
                    _enhancedSubject = null;
                }

                _sell[i] = current;
            }
        }
    }

    /// <summary>
    /// Commits the basket: re-confirms changed prices or an enhanced item first, then sends every line and the total the
    /// player saw as one batch.
    /// </summary>
    /// <param name="session">Trader session.</param>
    /// <param name="traderNetworkId">The trader.</param>
    /// <param name="now">Monotonic seconds; a double click on a question does not answer it (<see cref="AskFirst{T}"/>).</param>
    public TradeBasketStep PressSell(ITraderSession session, ulong traderNetworkId, double now)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (_sell.Count == 0)
        {
            return TradeBasketStep.Nothing;
        }

        if (this.IsSellPending)
        {
            return TradeBasketStep.Busy;
        }

        if (this.SellPricesChanged)
        {
            this.SellPricesChanged = false;
            _sellAsk.Ask(this.SellSubject(), now);
            return TradeBasketStep.ConfirmPrices;
        }

        if (_sellAsk.IsDoubleClick(now))
        {
            return TradeBasketStep.Nothing;
        }

        bool enhanced = this.SellNeedsEnhancedConfirm;
        bool favorite = this.SellNeedsFavoriteConfirm;
        if (enhanced || favorite)
        {
            // One question covers both warnings.
            _enhancedSubject = this.SellSubject();
            _favoriteSubject = favorite ? this.SellSubject() : null;
            _sellAsk.Ask(this.SellSubject(), now);
            return favorite ? TradeBasketStep.ConfirmFavorite : TradeBasketStep.ConfirmEnhanced;
        }

        if (!session.TrySellBatch(traderNetworkId, CollectionsMarshal.AsSpan(_sell), this.SellTotal))
        {
            return TradeBasketStep.Nothing;
        }

        this.IsSellPending = true;
        return TradeBasketStep.Sent;
    }

    /// <summary>Commits the cart: re-confirms changed prices first, refuses a total above <paramref name="gold"/>, then sends it.</summary>
    public TradeBasketStep PressBuy(ITraderSession session, TraderView trader, long gold, double now)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(trader);
        if (_buy.Count == 0)
        {
            return TradeBasketStep.Nothing;
        }

        if (this.IsBuyPending)
        {
            return TradeBasketStep.Busy;
        }

        if (this.BuyPricesChanged)
        {
            this.BuyPricesChanged = false;
            _buyAsk.Ask(this.BuyTotal, now);
            return TradeBasketStep.ConfirmPrices;
        }

        if (_buyAsk.IsDoubleClick(now))
        {
            return TradeBasketStep.Nothing;
        }

        if (this.BuyTotal > gold)
        {
            return TradeBasketStep.NotEnoughGold;
        }

        if (!session.TryBuyBatch(trader.TraderNetworkId, trader.Epoch, CollectionsMarshal.AsSpan(_buy), this.BuyTotal))
        {
            return TradeBasketStep.Nothing;
        }

        this.IsBuyPending = true;
        return TradeBasketStep.Sent;
    }

    /// <summary>
    /// Applies the server's answer: a success empties that side (the bag and wallet syncs carry the result); a refusal
    /// keeps the lines for the player to fix, and changed prices need a re-confirm.
    /// </summary>
    public void Apply(in TradeBatchReply reply)
    {
        bool sell = reply.Kind == TradeBatchKind.Sell;
        if (sell)
        {
            this.IsSellPending = false;
        }
        else
        {
            this.IsBuyPending = false;
        }

        // A success empties the side. The stock its own trade pushed may have arrived first and looked like a price
        // change, so that flag goes too.
        if (reply.IsOk)
        {
            (sell ? _sell : _buy).Clear();
            if (sell)
            {
                _enhancedSubject = null;
                this.SellPricesChanged = false;
            }
            else
            {
                this.BuyPricesChanged = false;
            }

            return;
        }

        if (reply.Error == TradeBatchError.PricesChanged)
        {
            if (sell)
            {
                this.SellPricesChanged = true;
            }
            else
            {
                this.BuyPricesChanged = true;
            }
        }
    }

    /// <summary>
    /// Gets what is said of too little money for the cart: the window, its notice and the server's refusal all ask here,
    /// so each names what the trader takes.
    /// </summary>
    public static string DescribeTooLittle(bool usesDiamonds) =>
        GameText.Get(usesDiamonds ? "trade_basket.not_enough_diamonds" : "trade_basket.not_enough_gold");

    /// <summary>Gets the toast for a refused batch of a trader that takes Diamonds or Gold.</summary>
    public static string DescribeFailure(in TradeBatchReply reply, bool usesDiamonds) => reply.Error switch
    {
        TradeBatchError.BagChanged => GameText.Get("trade_basket.failed_bag_changed"),
        TradeBatchError.NotSellable => GameText.Get("trade_basket.failed_not_sellable"),
        TradeBatchError.PricesChanged => GameText.Get("trade_basket.failed_prices_changed"),
        TradeBatchError.SoldOut => GameText.Get("trade_basket.failed_sold_out"),
        TradeBatchError.NotEnoughGold => DescribeTooLittle(usesDiamonds),
        TradeBatchError.BagFull => GameText.Get("trade_basket.failed_bag_full"),
        TradeBatchError.WalletFull => GameText.Get("trade_basket.failed_wallet_full"),
        TradeBatchError.None or TradeBatchError.InvalidRequest or TradeBatchError.DuplicateLine => reply.Status == OpStatus.OutOfRange
            ? GameText.Get("trade_basket.failed_too_far")
            : GameText.Get("trade_basket.failed"),
        _ => GameText.Get("trade_basket.failed"),
    };

    private void Remember(TraderView trader) => _pricedBy ??= trader;

    private void Reprice(TraderView trader, bool restocked)
    {
        for (int i = _sell.Count - 1; i >= 0; i--)
        {
            TradeBasketLine line = _sell[i];
            int price = trader.SellPriceOf(line.ItemId);
            if (price != line.UnitPrice)
            {
                this.SellPricesChanged = true;
                if (price <= 0)
                {
                    _sell.RemoveAt(i);
                    continue;
                }

                _sell[i] = line with { UnitPrice = price };
            }
        }

        for (int i = _buy.Count - 1; i >= 0; i--)
        {
            TradeBasketLine line = _buy[i];
            bool gone = (uint)line.Slot >= (uint)trader.ItemIds.Length || trader.ItemIds[line.Slot] != line.ItemId;
            if (gone)
            {
                this.BuyPricesChanged = true;
                _buy.RemoveAt(i);
                continue;
            }

            int price = trader.UnitPrices[line.Slot];
            int quantity = Math.Min(line.Quantity, trader.Remaining[line.Slot]);
            if (restocked || price != line.UnitPrice || quantity != line.Quantity)
            {
                this.BuyPricesChanged = true;
            }

            if (quantity <= 0)
            {
                _buy.RemoveAt(i);
            }
            else
            {
                _buy[i] = line with { UnitPrice = price, Quantity = quantity };
            }
        }
    }

    private static long Total(List<TradeBasketLine> lines)
    {
        long total = 0;
        for (int i = 0; i < lines.Count; i++)
        {
            total += lines[i].Subtotal;
        }

        return total;
    }

    private bool IsFavorite(uint itemId) => isFavorite?.Invoke(itemId) == true;

    private bool HasFavorite()
    {
        for (int i = 0; i < _sell.Count; i++)
        {
            if (this.IsFavorite(_sell[i].ItemId))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasEnhanced(List<TradeBasketLine> lines)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            if (lines[i].IsEnhanced)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasExtras(in ItemSlot slot) => slot.Enchantments.Count > 0 || !slot.Sockets.IsEmpty;

    private static int IndexOf(List<TradeBasketLine> lines, int slot)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            if (lines[i].Slot == slot)
            {
                return i;
            }
        }

        return -1;
    }

    // What an answer about the sell basket is given to: every staged piece and the total.
    private (long Total, int Lines) SellSubject()
    {
        HashCode lines = default;
        for (int i = 0; i < _sell.Count; i++)
        {
            lines.Add(_sell[i]);
        }

        return (this.SellTotal, lines.ToHashCode());
    }
}
