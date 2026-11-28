// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;
using Carbon.Contracts.Items.S2C;
using Carbon.Host.Networking;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>Audit ALLOC-6: exact-length <c>StatusEffectSync</c> columns are pooled per entry count.</summary>
public sealed class StatusEffectColumnPoolTests(ITestOutputHelper output)
{
    [Fact]
    public void Rent_CopiesEveryEntryIntoExactLengthColumns()
    {
        StatusEffectColumnPool pool = new();
        StatusEffectEntry[] entries = Entries(3);

        StatusEffectColumns columns = pool.Rent(entries);

        columns.Count.Should().Be(3);
        columns.EffectIds.Should().Equal(entries[0].EffectId, entries[1].EffectId, entries[2].EffectId);
        columns.Stacks.Should().Equal(entries[0].Stacks, entries[1].Stacks, entries[2].Stacks);
        columns.RemainingMs[1].Should().Be(entries[1].RemainingMs);
        columns.DurationMs[2].Should().Be(entries[2].DurationMs);
        columns.Magnitudes[0].Should().Be(entries[0].Magnitude);
        columns.SourceKinds[2].Should().Be(entries[2].SourceKind);
        columns.SourceIds[1].Should().Be(entries[1].SourceId);
        columns.Levels[2].Should().Be(entries[2].Level);
    }

    [Fact]
    public void Return_ThenRentSameCount_ReusesTheSameColumns()
    {
        StatusEffectColumnPool pool = new();
        StatusEffectColumns first = pool.Rent(Entries(4));
        pool.Return(first);

        StatusEffectColumns second = pool.Rent(Entries(4, seed: 7));
        StatusEffectColumns otherCount = pool.Rent(Entries(5));

        second.Should().BeSameAs(first);
        second.EffectIds[0].Should().Be(Entries(4, seed: 7)[0].EffectId, "reused columns are overwritten");
        otherCount.Should().NotBeSameAs(first, "columns are pooled per exact count");
    }

    [Fact]
    public void Rent_EmptySnapshot_ReturnsSharedEmptyColumnsThatAreNeverPooled()
    {
        StatusEffectColumnPool pool = new();

        StatusEffectColumns empty = pool.Rent([]);
        pool.Return(empty);

        empty.Should().BeSameAs(StatusEffectColumns.Empty);
        empty.Count.Should().Be(0);
    }

    [Fact]
    public void Return_OverPerCountLimit_DropsExtraSets()
    {
        StatusEffectColumnPool pool = new();
        StatusEffectColumns[] rented = new StatusEffectColumns[StatusEffectColumnPool.MaxSetsPerCount + 1];
        for (int i = 0; i < rented.Length; i++)
        {
            rented[i] = pool.Rent(Entries(2));
        }

        foreach (StatusEffectColumns c in rented)
        {
            pool.Return(c);
        }

        int reused = 0;
        for (int i = 0; i < rented.Length; i++)
        {
            if (Array.IndexOf(rented, pool.Rent(Entries(2))) >= 0)
            {
                reused++;
            }
        }

        reused.Should().Be(StatusEffectColumnPool.MaxSetsPerCount);
    }

    [Fact]
    public void ClearStatusEffectColumns_AfterSend_LeavesNoReferenceToPooledArrays()
    {
        StatusEffectColumnPool pool = new();
        StatusEffectColumns columns = pool.Rent(Entries(3));
        using StatusEffectSync packet = new();
        WorldOutboundSink.PopulateStatusEffectSync(packet, columns);

        WorldOutboundSink.ClearStatusEffectColumns(packet);

        packet.EffectIds.Should().BeEmpty();
        packet.Levels.Should().BeEmpty();
    }

    [Fact]
    public void RentPopulateReturn_SteadyState_AllocatesNothing()
    {
        StatusEffectColumnPool pool = new();
        using StatusEffectSync packet = new();
        StatusEffectEntry[][] snapshots = [Entries(2), Entries(5), Entries(5), Entries(8)];
        AllocationResult window = AllocationProbe.Measure(1_000, warmupIterations: 1_000, _ => SendOnce(pool, packet, snapshots));
        output.WriteLine($"4 snapshots per iteration: {window}");

        window.Bytes.Should().Be(0, $"steady-state status-effect syncs must reuse columns ({window})");
    }

    private static void SendOnce(StatusEffectColumnPool pool, StatusEffectSync packet, StatusEffectEntry[][] snapshots)
    {
        foreach (StatusEffectEntry[] entries in snapshots)
        {
            StatusEffectColumns columns = pool.Rent(entries);
            WorldOutboundSink.PopulateStatusEffectSync(packet, columns);
            WorldOutboundSink.ClearStatusEffectColumns(packet);
            pool.Return(columns);
        }
    }

    private static StatusEffectEntry[] Entries(int count, int seed = 1)
    {
        StatusEffectEntry[] entries = new StatusEffectEntry[count];
        for (int i = 0; i < count; i++)
        {
            int v = (seed * 10) + i + 1;
            entries[i] = new StatusEffectEntry((ushort)v, (byte)((i % 3) + 1), (uint)(v * 100), (uint)(v * 200), v * 0.5f, 1, (ushort)(100 + i), (byte)((i % 4) + 1));
        }

        return entries;
    }
}
