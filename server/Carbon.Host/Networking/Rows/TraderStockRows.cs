// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Items.Traders;
using Nalix.Abstractions;

namespace Carbon.Host.Networking.Rows;

/// <summary>
/// Poolable row buffers of an <c>OpenTraderReply</c>, managed by Nalix <c>TypedObjectPool&lt;TraderStockRows&gt;</c> and
/// exposed as exact-length <see cref="ReadOnlyMemory{T}"/> slices.
/// </summary>
internal sealed class TraderStockRows : IPoolable, IPoolStateTracked
{
    /// <summary>
    /// Backing capacity ceiling kept across pool returns so an outlier stock does not pin oversized buffers.
    /// </summary>
    internal const int MaxRetainedCapacity = 64;

    private int _poolState;
    private TraderOfferWire[] _offers = [];
    private TraderPriceWire[] _sellPrices = [];
    private int _offerCount;
    private int _sellCount;

    /// <summary>Initializes an empty <see cref="TraderStockRows"/> instance for object pooling.</summary>
    public TraderStockRows()
    {
    }

    /// <summary>Shared never-written rows used when a trader has neither offers nor sellable items.</summary>
    public static TraderStockRows Empty { get; } = new();

    /// <inheritdoc/>
    ref int IPoolStateTracked.PoolState => ref _poolState;

    /// <summary>Allocated capacity of the offer rows.</summary>
    public int OfferCapacity => _offers.Length;

    /// <summary>Allocated capacity of the sell price rows.</summary>
    public int SellCapacity => _sellPrices.Length;

    /// <summary>Active stock slots.</summary>
    public ReadOnlyMemory<TraderOfferWire> Offers => _offers.AsMemory(0, _offerCount);

    /// <summary>Active buyback prices.</summary>
    public ReadOnlyMemory<TraderPriceWire> SellPrices => _sellPrices.AsMemory(0, _sellCount);

    /// <summary>Copies <paramref name="stock"/> into grow-only pooled buffers.</summary>
    /// <param name="stock">Source trader stock snapshot.</param>
    internal void CopyFrom(in TraderStockSnapshot stock)
    {
        _offerCount = stock.ItemIds.Length;
        if (_offers.Length < _offerCount)
        {
            _offers = new TraderOfferWire[NextCapacity(_offerCount)];
        }

        ReadOnlySpan<ushort> itemIds = stock.ItemIds.Span;
        ReadOnlySpan<int> unitPrices = stock.UnitPrices.Span;
        ReadOnlySpan<ushort> stocked = stock.Stocked.Span;
        ReadOnlySpan<ushort> remaining = stock.Remaining.Span;
        for (int i = 0; i < _offerCount; i++)
        {
            _offers[i] = new TraderOfferWire { ItemId = itemIds[i], UnitPrice = unitPrices[i], Stocked = stocked[i], Remaining = remaining[i] };
        }

        _sellCount = stock.SellItemIds.Length;
        if (_sellPrices.Length < _sellCount)
        {
            _sellPrices = new TraderPriceWire[NextCapacity(_sellCount)];
        }

        ReadOnlySpan<ushort> sellItemIds = stock.SellItemIds.Span;
        ReadOnlySpan<int> prices = stock.SellPrices.Span;
        for (int i = 0; i < _sellCount; i++)
        {
            _sellPrices[i] = new TraderPriceWire { ItemId = sellItemIds[i], UnitPrice = prices[i] };
        }
    }

    /// <inheritdoc/>
    public void ResetForPool()
    {
        _offerCount = 0;
        _sellCount = 0;
        if (_offers.Length > MaxRetainedCapacity)
        {
            _offers = [];
        }

        if (_sellPrices.Length > MaxRetainedCapacity)
        {
            _sellPrices = [];
        }
    }

    private static int NextCapacity(int needed) =>
        needed <= MaxRetainedCapacity
            ? Math.Min(MaxRetainedCapacity, Math.Max(8, (int)BitOperations.RoundUpToPowerOf2((uint)needed)))
            : needed;
}
