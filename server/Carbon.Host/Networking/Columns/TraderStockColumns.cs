// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Nalix.Abstractions;
using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Host.Networking.Columns;

/// <summary>
/// Poolable structure-of-arrays columns for <c>TraderStock</c>, managed by Nalix
/// <c>TypedObjectPool&lt;TraderStockColumns&gt;</c> and exposed as exact-length <see cref="ReadOnlyMemory{T}"/> slices.
/// </summary>
internal sealed class TraderStockColumns : IPoolable, IPoolStateTracked
{
    /// <summary>
    /// Backing capacity ceiling kept across pool returns so an outlier stock does not pin oversized buffers.
    /// </summary>
    internal const int MaxRetainedCapacity = 64;

    private int _poolState;
    private ushort[] _itemIds = [];
    private int[] _unitPrices = [];
    private ushort[] _stocked = [];
    private ushort[] _remaining = [];
    private ushort[] _sellItemIds = [];
    private int[] _sellPrices = [];
    private int _offerCount;
    private int _sellCount;

    /// <summary>Initializes an empty <see cref="TraderStockColumns"/> instance for object pooling.</summary>
    public TraderStockColumns()
    {
    }

    /// <summary>Shared immutable empty column set used when a trader has neither offers nor sellable items.</summary>
    public static TraderStockColumns Empty { get; } = new();

    /// <inheritdoc/>
    ref int IPoolStateTracked.PoolState => ref _poolState;

    /// <summary>Number of stock offer slots in the current slice.</summary>
    public int OfferCount => _offerCount;

    /// <summary>Number of sellable item slots in the current slice.</summary>
    public int SellCount => _sellCount;

    /// <summary>Allocated capacity for offer column arrays.</summary>
    public int OfferCapacity => _itemIds.Length;

    /// <summary>Allocated capacity for sell column arrays.</summary>
    public int SellCapacity => _sellItemIds.Length;

    /// <summary>Active slice of offer item IDs.</summary>
    public ReadOnlyMemory<ushort> ItemIds => _itemIds.AsMemory(0, _offerCount);

    /// <summary>Active slice of offer unit prices.</summary>
    public ReadOnlyMemory<int> UnitPrices => _unitPrices.AsMemory(0, _offerCount);

    /// <summary>Active slice of stocked quantities.</summary>
    public ReadOnlyMemory<ushort> Stocked => _stocked.AsMemory(0, _offerCount);

    /// <summary>Active slice of remaining quantities.</summary>
    public ReadOnlyMemory<ushort> Remaining => _remaining.AsMemory(0, _offerCount);

    /// <summary>Active slice of sellable player item IDs.</summary>
    public ReadOnlyMemory<ushort> SellItemIds => _sellItemIds.AsMemory(0, _sellCount);

    /// <summary>Active slice of vendor buyback prices.</summary>
    public ReadOnlyMemory<int> SellPrices => _sellPrices.AsMemory(0, _sellCount);

    /// <summary>Copies offer and sell slices from <paramref name="stock"/> into grow-only pooled buffers.</summary>
    /// <param name="stock">Source trader stock snapshot.</param>
    internal void CopyFrom(in TraderStockSnapshot stock)
    {
        int offerCount = stock.ItemIds.Length;
        if (offerCount == 0)
        {
            _offerCount = 0;
        }
        else
        {
            if (_itemIds.Length < offerCount)
            {
                int nextCap = NextCapacity(offerCount);
                _itemIds = new ushort[nextCap];
                _unitPrices = new int[nextCap];
                _stocked = new ushort[nextCap];
                _remaining = new ushort[nextCap];
            }

            stock.ItemIds.Span.CopyTo(_itemIds);
            stock.UnitPrices.Span.CopyTo(_unitPrices);
            stock.Stocked.Span.CopyTo(_stocked);
            stock.Remaining.Span.CopyTo(_remaining);
            _offerCount = offerCount;
        }

        int sellCount = stock.SellItemIds.Length;
        if (sellCount == 0)
        {
            _sellCount = 0;
        }
        else
        {
            if (_sellItemIds.Length < sellCount)
            {
                int nextCap = NextCapacity(sellCount);
                _sellItemIds = new ushort[nextCap];
                _sellPrices = new int[nextCap];
            }

            stock.SellItemIds.Span.CopyTo(_sellItemIds);
            stock.SellPrices.Span.CopyTo(_sellPrices);
            _sellCount = sellCount;
        }
    }

    /// <inheritdoc/>
#pragma warning disable NALIX120 // IPoolStateTracked._poolState is owned exclusively by TypedObjectPool<TraderStockColumns>.
    public void ResetForPool()
    {
        _offerCount = 0;
        _sellCount = 0;
        if (_itemIds.Length > MaxRetainedCapacity)
        {
            _itemIds = [];
            _unitPrices = [];
            _stocked = [];
            _remaining = [];
        }

        if (_sellItemIds.Length > MaxRetainedCapacity)
        {
            _sellItemIds = [];
            _sellPrices = [];
        }
    }
#pragma warning restore NALIX120

    private static int NextCapacity(int needed) =>
        needed <= MaxRetainedCapacity
            ? Math.Min(MaxRetainedCapacity, Math.Max(8, (int)BitOperations.RoundUpToPowerOf2((uint)needed)))
            : needed;
}
