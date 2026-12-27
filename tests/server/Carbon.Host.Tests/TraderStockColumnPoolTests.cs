// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Host.Networking.Sinks;
using System;
using Carbon.Contracts.Items.Traders;
using Carbon.Contracts.Items.Traders.S2C;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Framework.Memory.Objects;
using Xunit;
using Xunit.Abstractions;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Host.Networking.Columns;

namespace Carbon.Host.Tests;

/// <summary>
/// <see cref="TraderStockColumns"/> uses Nalix <see cref="TypedObjectPool{T}"/> with
/// <see cref="Nalix.Abstractions.IPoolable"/> and <see cref="Nalix.Abstractions.IPoolStateTracked"/>, exposing exact-length
/// <see cref="ReadOnlyMemory{T}"/> slices so <c>TraderStockChangedEvent</c> dispatches allocate nothing in steady state.
/// </summary>
public sealed class TraderStockColumnPoolTests(ITestOutputHelper output)
{
    [Fact]
    public void CopyFrom_CopiesOfferAndSellColumnsIntoExactLengthSlices()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<TraderStockColumns> pool = manager.GetTypedPool<TraderStockColumns>();
        TraderStockSnapshot snapshot = Snapshot(offers: 3, sells: 2);

        TraderStockColumns columns = pool.Get();
        columns.CopyFrom(in snapshot);

        _ = columns.OfferCount.Should().Be(3);
        _ = columns.SellCount.Should().Be(2);
        _ = columns.ItemIds.ToArray().Should().Equal(snapshot.ItemIds.ToArray());
        _ = columns.UnitPrices.ToArray().Should().Equal(snapshot.UnitPrices.ToArray());
        _ = columns.Stocked.ToArray().Should().Equal(snapshot.Stocked.ToArray());
        _ = columns.Remaining.ToArray().Should().Equal(snapshot.Remaining.ToArray());
        _ = columns.SellItemIds.ToArray().Should().Equal(snapshot.SellItemIds.ToArray());
        _ = columns.SellPrices.ToArray().Should().Equal(snapshot.SellPrices.ToArray());
        pool.Return(columns);
    }

#pragma warning disable NALIX121 // Intentional pool reuse assertions under test.
    [Fact]
    public void Return_ThenGetForDifferentCountWithinCapacity_ReusesInstanceAndShrinksSlices()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<TraderStockColumns> pool = manager.GetTypedPool<TraderStockColumns>();

        TraderStockColumns first = pool.Get();
        first.CopyFrom(Snapshot(offers: 4, sells: 3));
        int initialOfferCap = first.OfferCapacity;
        int initialSellCap = first.SellCapacity;
        pool.Return(first);

        TraderStockSnapshot next = Snapshot(offers: 2, sells: 5, seed: 7);
        TraderStockColumns second = pool.Get();
        second.CopyFrom(in next);

        _ = second.Should().BeSameAs(first);
        _ = second.OfferCapacity.Should().Be(initialOfferCap);
        _ = second.SellCapacity.Should().Be(initialSellCap);
        _ = second.OfferCount.Should().Be(2);
        _ = second.SellCount.Should().Be(5);
        _ = second.ItemIds.Span[0].Should().Be(next.ItemIds.Span[0]);
        _ = second.SellPrices.Span[4].Should().Be(next.SellPrices.Span[4]);
        pool.Return(second);
    }

    [Fact]
    public void ResetForPool_OversizedColumns_ReleasesOversizedBackingArrays()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<TraderStockColumns> pool = manager.GetTypedPool<TraderStockColumns>();

        TraderStockColumns large = pool.Get();
        large.CopyFrom(Snapshot(offers: TraderStockColumns.MaxRetainedCapacity + 8, sells: TraderStockColumns.MaxRetainedCapacity + 4));
        _ = large.OfferCapacity.Should().BeGreaterThan(TraderStockColumns.MaxRetainedCapacity);
        _ = large.SellCapacity.Should().BeGreaterThan(TraderStockColumns.MaxRetainedCapacity);

        pool.Return(large);

        TraderStockColumns reused = pool.Get();
        _ = reused.Should().BeSameAs(large);
        _ = reused.OfferCount.Should().Be(0);
        _ = reused.SellCount.Should().Be(0);
        _ = reused.OfferCapacity.Should().Be(0);
        _ = reused.SellCapacity.Should().Be(0);
        pool.Return(reused);
    }
#pragma warning restore NALIX121

    [Fact]
    public void PopulateAndClear_SteadyState_AllocatesNothing()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<TraderStockColumns> pool = manager.GetTypedPool<TraderStockColumns>();
        using TraderStockChangedEvent packet = new();
        TraderStockSnapshot[] snapshots =
        [
            Snapshot(offers: 3, sells: 2, seed: 1),
            Snapshot(offers: 6, sells: 4, seed: 2),
            Snapshot(offers: 1, sells: 0, seed: 3),
            Snapshot(offers: 4, sells: 5, seed: 4),
        ];

        AllocationResult window = AllocationProbe.Measure(1_000, warmupIterations: 1_000, _ => SendOnce(pool, packet, snapshots));
        output.WriteLine($"4 trader stock syncs per iteration: {window}");

        _ = window.Bytes.Should().Be(0, $"steady-state TraderStock columns must allocate nothing ({window})");
    }

    private static void SendOnce(
        TypedObjectPool<TraderStockColumns> pool,
        TraderStockChangedEvent packet,
        TraderStockSnapshot[] snapshots)
    {
        for (int i = 0; i < snapshots.Length; i++)
        {
            ref readonly TraderStockSnapshot snapshot = ref snapshots[i];
            TraderStockColumns columns = pool.Get();
            columns.CopyFrom(in snapshot);
            CommerceOutboundSink.PopulateTraderStockChangedEvent(
                packet,
                snapshot.TraderNetworkId,
                snapshot.Kind,
                snapshot.Epoch,
                snapshot.SecondsUntilRestock,
                snapshot.CanRepair,
                currency: 1,
                columns);
            CommerceOutboundSink.ClearTraderStockColumns(packet);
            pool.Return(columns);
        }
    }

    private static TraderStockSnapshot Snapshot(int offers, int sells, int seed = 1)
    {
        ushort[] itemIds = new ushort[offers];
        int[] unitPrices = new int[offers];
        ushort[] stocked = new ushort[offers];
        ushort[] remaining = new ushort[offers];
        for (int i = 0; i < offers; i++)
        {
            itemIds[i] = (ushort)((seed * 100) + i + 1);
            unitPrices[i] = (i + 1) * 25;
            stocked[i] = (ushort)(10 + i);
            remaining[i] = (ushort)(5 + i);
        }

        ushort[] sellIds = new ushort[sells];
        int[] sellPrices = new int[sells];
        for (int i = 0; i < sells; i++)
        {
            sellIds[i] = (ushort)((seed * 200) + i + 1);
            sellPrices[i] = (i + 1) * 12;
        }

        return new TraderStockSnapshot(
            TraderNetworkId: 77UL,
            Kind: TraderKind.Merchant,
            Epoch: 12L,
            SecondsUntilRestock: 600,
            ItemIds: itemIds,
            UnitPrices: unitPrices,
            Stocked: stocked,
            Remaining: remaining,
            SellItemIds: sellIds,
            SellPrices: sellPrices,
            CanRepair: true);
    }
}
