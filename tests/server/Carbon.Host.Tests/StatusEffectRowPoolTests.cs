// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Runtime.Networking.Rows;
using Carbon.Runtime.Networking.Sinks.Combat;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Framework.Memory.Objects;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>
/// Audit ALLOC-6: <see cref="StatusEffectRows"/> uses Nalix <see cref="TypedObjectPool{T}"/> with
/// <see cref="Nalix.Abstractions.IPoolable"/> and <see cref="Nalix.Abstractions.IPoolStateTracked"/>, exposing exact-length
/// <see cref="ReadOnlyMemory{T}"/> slices so stable and varying status snapshots allocate nothing in steady state.
/// </summary>
public sealed class StatusEffectRowPoolTests(ITestOutputHelper output)
{
    [Fact]
    public void CopyFrom_CopiesEveryEntryIntoExactLengthSlices()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<StatusEffectRows> pool = manager.GetTypedPool<StatusEffectRows>();
        StatusEffectEntry[] entries = Entries(3);

        StatusEffectRows columns = pool.Get();
        columns.CopyFrom(entries);

        columns.Count.Should().Be(3);
        columns.Rows.ToArray().Should().Equal(entries.Select(static e => new StatusEffectWire
        {
            EffectId = e.EffectId,
            Stacks = e.Stacks,
            RemainingMs = e.RemainingMs,
            DurationMs = e.DurationMs,
            Magnitude = e.Magnitude,
            SourceKind = e.SourceKind,
            SourceId = e.SourceId,
            Level = e.Level,
        }));
        pool.Return(columns);
    }

#pragma warning disable NALIX121 // Intentional pool reuse and double-return assertions under test.
    [Fact]
    public void Return_ThenGetForDifferentCountWithinCapacity_ReusesInstanceAndShrinksSlices()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<StatusEffectRows> pool = manager.GetTypedPool<StatusEffectRows>();

        StatusEffectRows first = pool.Get();
        first.CopyFrom(Entries(4));
        int initialCapacity = first.Capacity;
        pool.Return(first);

        StatusEffectRows second = pool.Get();
        second.CopyFrom(Entries(5, seed: 7));

        second.Should().BeSameAs(first);
        second.Capacity.Should().Be(initialCapacity, "power-of-2 capacity absorbs count growth without reallocating");
        second.Count.Should().Be(5);
        second.Rows.Span[0].EffectId.Should().Be(Entries(5, seed: 7)[0].EffectId, "reused rows are overwritten");

        pool.Return(second);
        StatusEffectRows smaller = pool.Get();
        smaller.CopyFrom(Entries(2, seed: 3));
        smaller.Count.Should().Be(2);
        smaller.Rows.Length.Should().Be(2);
        pool.Return(smaller);
    }

    [Fact]
    public void ResetForPool_OversizedColumns_ReleasesOversizedBackingArrays()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<StatusEffectRows> pool = manager.GetTypedPool<StatusEffectRows>();

        StatusEffectRows large = pool.Get();
        large.CopyFrom(Entries(StatusEffectRows.MaxRetainedCapacity + 8));
        large.Capacity.Should().BeGreaterThan(StatusEffectRows.MaxRetainedCapacity);

        pool.Return(large);

        StatusEffectRows reused = pool.Get();
        reused.Should().BeSameAs(large);
        reused.Count.Should().Be(0);
        reused.Capacity.Should().Be(0, "outlier capacity above MaxRetainedCapacity is dropped on ResetForPool");
        pool.Return(reused);
    }

    [Fact]
    public void Return_SameInstanceTwice_IsRejectedByNalixPoolStateTracking()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<StatusEffectRows> pool = manager.GetTypedPool<StatusEffectRows>();

        StatusEffectRows instance = pool.Get();
        pool.Return(instance);
        pool.Return(instance);

        StatusEffectRows a = pool.Get();
        StatusEffectRows b = pool.Get();
        b.Should().NotBeSameAs(a, "duplicate Return must be rejected by IPoolStateTracked");
        pool.Return(a);
        pool.Return(b);
    }
#pragma warning restore NALIX121

    [Fact]
    public void ClearStatusEffectRows_AfterSend_LeavesNoReferenceToPooledArrays()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<StatusEffectRows> pool = manager.GetTypedPool<StatusEffectRows>();
        StatusEffectRows columns = pool.Get();
        columns.CopyFrom(Entries(3));

        using StatusEffectsChangedEvent packet = new();
        StatusEffectSink.PopulateStatusEffectsChangedEvent(packet, columns);

        StatusEffectSink.ClearStatusEffectRows(packet);

        packet.Effects.IsEmpty.Should().BeTrue();
        pool.Return(columns);
    }

    [Fact]
    public void RentPopulateReturn_SteadyState_AllocatesNothing()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<StatusEffectRows> pool = manager.GetTypedPool<StatusEffectRows>();
        using StatusEffectsChangedEvent packet = new();
        StatusEffectEntry[][] snapshots = [Entries(2), Entries(5), Entries(5), Entries(8)];
        AllocationResult window = AllocationProbe.Measure(1_000, warmupIterations: 1_000, _ => SendOnce(pool, packet, snapshots));
        output.WriteLine($"4 snapshots per iteration: {window}");

        window.Bytes.Should().Be(0, $"steady-state status-effect syncs must reuse columns ({window})");
    }

    private static void SendOnce(TypedObjectPool<StatusEffectRows> pool, StatusEffectsChangedEvent packet, StatusEffectEntry[][] snapshots)
    {
        foreach (StatusEffectEntry[] entries in snapshots)
        {
            StatusEffectRows columns = pool.Get();
            columns.CopyFrom(entries);
            StatusEffectSink.PopulateStatusEffectsChangedEvent(packet, columns);
            StatusEffectSink.ClearStatusEffectRows(packet);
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
