// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Host.Networking.Sinks;
using System;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Framework.Memory.Objects;
using Xunit;
using Xunit.Abstractions;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Host.Networking.Columns;
using Carbon.Contracts.Entities.Vitals.S2C;

namespace Carbon.Host.Tests;

/// <summary>
/// Audit ALLOC-6: <see cref="StatusEffectColumns"/> uses Nalix <see cref="TypedObjectPool{T}"/> with
/// <see cref="Nalix.Abstractions.IPoolable"/> and <see cref="Nalix.Abstractions.IPoolStateTracked"/>, exposing exact-length
/// <see cref="ReadOnlyMemory{T}"/> slices so stable and varying status snapshots allocate nothing in steady state.
/// </summary>
public sealed class StatusEffectColumnPoolTests(ITestOutputHelper output)
{
    [Fact]
    public void CopyFrom_CopiesEveryEntryIntoExactLengthSlices()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<StatusEffectColumns> pool = manager.GetTypedPool<StatusEffectColumns>();
        StatusEffectEntry[] entries = Entries(3);

        StatusEffectColumns columns = pool.Get();
        columns.CopyFrom(entries);

        columns.Count.Should().Be(3);
        columns.EffectIds.ToArray().Should().Equal(entries[0].EffectId, entries[1].EffectId, entries[2].EffectId);
        columns.Stacks.ToArray().Should().Equal(entries[0].Stacks, entries[1].Stacks, entries[2].Stacks);
        columns.RemainingMs.Span[1].Should().Be(entries[1].RemainingMs);
        columns.DurationMs.Span[2].Should().Be(entries[2].DurationMs);
        columns.Magnitudes.Span[0].Should().Be(entries[0].Magnitude);
        columns.SourceKinds.Span[2].Should().Be(entries[2].SourceKind);
        columns.SourceIds.Span[1].Should().Be(entries[1].SourceId);
        columns.Levels.Span[2].Should().Be(entries[2].Level);
        pool.Return(columns);
    }

#pragma warning disable NALIX121 // Intentional pool reuse and double-return assertions under test.
    [Fact]
    public void Return_ThenGetForDifferentCountWithinCapacity_ReusesInstanceAndShrinksSlices()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<StatusEffectColumns> pool = manager.GetTypedPool<StatusEffectColumns>();

        StatusEffectColumns first = pool.Get();
        first.CopyFrom(Entries(4));
        int initialCapacity = first.Capacity;
        pool.Return(first);

        StatusEffectColumns second = pool.Get();
        second.CopyFrom(Entries(5, seed: 7));

        second.Should().BeSameAs(first);
        second.Capacity.Should().Be(initialCapacity, "power-of-2 capacity absorbs count growth without reallocating");
        second.Count.Should().Be(5);
        second.EffectIds.Span[0].Should().Be(Entries(5, seed: 7)[0].EffectId, "reused columns are overwritten");

        pool.Return(second);
        StatusEffectColumns smaller = pool.Get();
        smaller.CopyFrom(Entries(2, seed: 3));
        smaller.Count.Should().Be(2);
        smaller.EffectIds.Length.Should().Be(2);
        pool.Return(smaller);
    }

    [Fact]
    public void ResetForPool_OversizedColumns_ReleasesOversizedBackingArrays()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<StatusEffectColumns> pool = manager.GetTypedPool<StatusEffectColumns>();

        StatusEffectColumns large = pool.Get();
        large.CopyFrom(Entries(StatusEffectColumns.MaxRetainedCapacity + 8));
        large.Capacity.Should().BeGreaterThan(StatusEffectColumns.MaxRetainedCapacity);

        pool.Return(large);

        StatusEffectColumns reused = pool.Get();
        reused.Should().BeSameAs(large);
        reused.Count.Should().Be(0);
        reused.Capacity.Should().Be(0, "outlier capacity above MaxRetainedCapacity is dropped on ResetForPool");
        pool.Return(reused);
    }

    [Fact]
    public void Return_SameInstanceTwice_IsRejectedByNalixPoolStateTracking()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<StatusEffectColumns> pool = manager.GetTypedPool<StatusEffectColumns>();

        StatusEffectColumns instance = pool.Get();
        pool.Return(instance);
        pool.Return(instance);

        StatusEffectColumns a = pool.Get();
        StatusEffectColumns b = pool.Get();
        b.Should().NotBeSameAs(a, "duplicate Return must be rejected by IPoolStateTracked");
        pool.Return(a);
        pool.Return(b);
    }
#pragma warning restore NALIX121

    [Fact]
    public void ClearStatusEffectColumns_AfterSend_LeavesNoReferenceToPooledArrays()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<StatusEffectColumns> pool = manager.GetTypedPool<StatusEffectColumns>();
        StatusEffectColumns columns = pool.Get();
        columns.CopyFrom(Entries(3));

        using StatusEffectsChangedEvent packet = new();
        StatusEffectSink.PopulateStatusEffectsChangedEvent(packet, columns);

        StatusEffectSink.ClearStatusEffectColumns(packet);

        packet.EffectIds.IsEmpty.Should().BeTrue();
        packet.Levels.IsEmpty.Should().BeTrue();
        pool.Return(columns);
    }

    [Fact]
    public void RentPopulateReturn_SteadyState_AllocatesNothing()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<StatusEffectColumns> pool = manager.GetTypedPool<StatusEffectColumns>();
        using StatusEffectsChangedEvent packet = new();
        StatusEffectEntry[][] snapshots = [Entries(2), Entries(5), Entries(5), Entries(8)];
        AllocationResult window = AllocationProbe.Measure(1_000, warmupIterations: 1_000, _ => SendOnce(pool, packet, snapshots));
        output.WriteLine($"4 snapshots per iteration: {window}");

        window.Bytes.Should().Be(0, $"steady-state status-effect syncs must reuse columns ({window})");
    }

    private static void SendOnce(TypedObjectPool<StatusEffectColumns> pool, StatusEffectsChangedEvent packet, StatusEffectEntry[][] snapshots)
    {
        foreach (StatusEffectEntry[] entries in snapshots)
        {
            StatusEffectColumns columns = pool.Get();
            columns.CopyFrom(entries);
            StatusEffectSink.PopulateStatusEffectsChangedEvent(packet, columns);
            StatusEffectSink.ClearStatusEffectColumns(packet);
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
