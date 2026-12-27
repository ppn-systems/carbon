// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Host.Networking.Sinks;
using System;
using System.Linq;
using Carbon.Contracts.Items.Traders;
using Carbon.Contracts.Items.Traders.S2C;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Framework.Memory.Objects;
using Xunit;
using Xunit.Abstractions;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Host.Networking.Rows;

namespace Carbon.Host.Tests;

/// <summary>
/// <see cref="TraderStockRows"/> uses Nalix <see cref="TypedObjectPool{T}"/> with
/// <see cref="Nalix.Abstractions.IPoolable"/> and <see cref="Nalix.Abstractions.IPoolStateTracked"/>, exposing exact-length
/// <see cref="ReadOnlyMemory{T}"/> slices so <c>OpenTraderReply</c> dispatches allocate nothing in steady state.
/// </summary>
public sealed class TraderStockRowPoolTests(ITestOutputHelper output)
{
    [Fact]
    public void CopyFrom_CopiesOfferAndSellColumnsIntoExactLengthSlices()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<TraderStockRows> pool = manager.GetTypedPool<TraderStockRows>();
        TraderStockSnapshot snapshot = Snapshot(offers: 3, sells: 2);

        TraderStockRows columns = pool.Get();
        columns.CopyFrom(in snapshot);

        _ = columns.Offers.ToArray().Should().Equal(Enumerable.Range(0, 3).Select(i => new TraderOfferWire
        {
            ItemId = snapshot.ItemIds.Span[i],
            UnitPrice = snapshot.UnitPrices.Span[i],
            Stocked = snapshot.Stocked.Span[i],
            Remaining = snapshot.Remaining.Span[i],
        }));
        _ = columns.SellPrices.ToArray().Should().Equal(Enumerable.Range(0, 2).Select(i => new TraderPriceWire
        {
            ItemId = snapshot.SellItemIds.Span[i],
            UnitPrice = snapshot.SellPrices.Span[i],
        }));
        pool.Return(columns);
    }

#pragma warning disable NALIX121 // Intentional pool reuse assertions under test.
    [Fact]
    public void Return_ThenGetForDifferentCountWithinCapacity_ReusesInstanceAndShrinksSlices()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<TraderStockRows> pool = manager.GetTypedPool<TraderStockRows>();

        TraderStockRows first = pool.Get();
        first.CopyFrom(Snapshot(offers: 4, sells: 3));
        int initialOfferCap = first.OfferCapacity;
        int initialSellCap = first.SellCapacity;
        pool.Return(first);

        TraderStockSnapshot next = Snapshot(offers: 2, sells: 5, seed: 7);
        TraderStockRows second = pool.Get();
        second.CopyFrom(in next);

        _ = second.Should().BeSameAs(first);
        _ = second.OfferCapacity.Should().Be(initialOfferCap);
        _ = second.SellCapacity.Should().Be(initialSellCap);
        _ = second.Offers.Length.Should().Be(2);
        _ = second.SellPrices.Length.Should().Be(5);
        _ = second.Offers.Span[0].ItemId.Should().Be(next.ItemIds.Span[0]);
        _ = second.SellPrices.Span[4].UnitPrice.Should().Be(next.SellPrices.Span[4]);
        pool.Return(second);
    }

    [Fact]
    public void ResetForPool_OversizedColumns_ReleasesOversizedBackingArrays()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<TraderStockRows> pool = manager.GetTypedPool<TraderStockRows>();

        TraderStockRows large = pool.Get();
        large.CopyFrom(Snapshot(offers: TraderStockRows.MaxRetainedCapacity + 8, sells: TraderStockRows.MaxRetainedCapacity + 4));
        _ = large.OfferCapacity.Should().BeGreaterThan(TraderStockRows.MaxRetainedCapacity);
        _ = large.SellCapacity.Should().BeGreaterThan(TraderStockRows.MaxRetainedCapacity);

        pool.Return(large);

        TraderStockRows reused = pool.Get();
        _ = reused.Should().BeSameAs(large);
        _ = reused.Offers.Length.Should().Be(0);
        _ = reused.SellPrices.Length.Should().Be(0);
        _ = reused.OfferCapacity.Should().Be(0);
        _ = reused.SellCapacity.Should().Be(0);
        pool.Return(reused);
    }
#pragma warning restore NALIX121

    [Fact]
    public void PopulateAndClear_SteadyState_AllocatesNothing()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<TraderStockRows> pool = manager.GetTypedPool<TraderStockRows>();
        using OpenTraderReply packet = new();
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
        TypedObjectPool<TraderStockRows> pool,
        OpenTraderReply packet,
        TraderStockSnapshot[] snapshots)
    {
        for (int i = 0; i < snapshots.Length; i++)
        {
            ref readonly TraderStockSnapshot snapshot = ref snapshots[i];
            TraderStockRows columns = pool.Get();
            columns.CopyFrom(in snapshot);
            CommerceOutboundSink.PopulateOpenTraderReply(
                packet,
                snapshot.TraderNetworkId,
                snapshot.Kind,
                snapshot.Epoch,
                snapshot.SecondsUntilRestock,
                snapshot.CanRepair,
                usesDiamonds: true,
                columns);
            CommerceOutboundSink.ClearTraderStockRows(packet);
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
