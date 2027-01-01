// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Runtime.Networking.Rows;
using Carbon.Runtime.Networking.Sinks.Replication;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Framework.Memory.Objects;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>
/// <see cref="CooldownRows"/> uses Nalix <see cref="TypedObjectPool{T}"/> with
/// <see cref="Nalix.Abstractions.IPoolable"/> and <see cref="Nalix.Abstractions.IPoolStateTracked"/>, exposing exact-length
/// <see cref="ReadOnlyMemory{T}"/> slices so 3Hz <c>PlayerStatsChangedEvent</c> cooldown dispatches allocate nothing in steady state.
/// </summary>
public sealed class CooldownRowPoolTests(ITestOutputHelper output)
{
    [Fact]
    public void CopyFrom_CopiesEveryEntryIntoExactLengthSlices()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<CooldownRows> pool = manager.GetTypedPool<CooldownRows>();
        CooldownEntry[] entries = Entries(3);

        CooldownRows columns = pool.Get();
        columns.CopyFrom(entries);

        columns.Count.Should().Be(3);
        columns.Rows.ToArray().Should().Equal(entries.Select(static e => new SkillCooldownWire { SkillId = e.SkillId, RemainingSeconds = e.RemainingSeconds }));
        pool.Return(columns);
    }

#pragma warning disable NALIX121 // Intentional pool reuse and double-return assertions under test.
    [Fact]
    public void Return_ThenGetForDifferentCountWithinCapacity_ReusesInstanceAndShrinksSlices()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<CooldownRows> pool = manager.GetTypedPool<CooldownRows>();

        CooldownRows first = pool.Get();
        first.CopyFrom(Entries(3));
        int initialCapacity = first.Capacity;
        pool.Return(first);

        CooldownRows second = pool.Get();
        second.CopyFrom(Entries(5, seed: 7));

        second.Should().BeSameAs(first);
        second.Capacity.Should().Be(initialCapacity);
        second.Count.Should().Be(5);
        second.Rows.Span[0].SkillId.Should().Be(Entries(5, seed: 7)[0].SkillId);
        pool.Return(second);
    }

    [Fact]
    public void ResetForPool_OversizedColumns_ReleasesOversizedBackingArrays()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<CooldownRows> pool = manager.GetTypedPool<CooldownRows>();

        CooldownRows large = pool.Get();
        large.CopyFrom(Entries(CooldownRows.MaxRetainedCapacity + 16));
        large.Capacity.Should().BeGreaterThan(CooldownRows.MaxRetainedCapacity);

        pool.Return(large);

        CooldownRows reused = pool.Get();
        reused.Should().BeSameAs(large);
        reused.Count.Should().Be(0);
        reused.Capacity.Should().Be(0);
        pool.Return(reused);
    }

    [Fact]
    public void Return_SameInstanceTwice_IsRejectedByNalixPoolStateTracking()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<CooldownRows> pool = manager.GetTypedPool<CooldownRows>();

        CooldownRows instance = pool.Get();
        pool.Return(instance);
        pool.Return(instance);

        CooldownRows a = pool.Get();
        CooldownRows b = pool.Get();
        b.Should().NotBeSameAs(a);
        pool.Return(a);
        pool.Return(b);
    }
#pragma warning restore NALIX121

    [Fact]
    public void PopulateAndClear_SteadyState_AllocatesNothing()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<CooldownRows> pool = manager.GetTypedPool<CooldownRows>();
        using PlayerStatsChangedEvent packet = new();
        PlayerStatsSnapshot snapshot = new(
            Power: 4_000UL,
            Potential: 210UL,
            CurrentHealth: 100f,
            MaxHealth: 150f,
            CurrentMana: 80f,
            MaxMana: 100f,
            CurrentStamina: 90f,
            MaxStamina: 100f,
            Defense: 12f,
            Traits: default,
            UnlockedSkillMask: default,
            ProgressionBlob: ReadOnlyMemory<byte>.Empty);
        CooldownEntry[][] sets = [Entries(2), Entries(4), Entries(1), Entries(6)];

        AllocationResult window = AllocationProbe.Measure(1_000, warmupIterations: 1_000, _ => SendOnce(pool, packet, in snapshot, sets));
        output.WriteLine($"4 syncs per iteration: {window}");

        window.Bytes.Should().Be(0, $"steady-state PlayerStatsChangedEvent cooldowns must allocate nothing ({window})");
    }

    private static void SendOnce(
        TypedObjectPool<CooldownRows> pool,
        PlayerStatsChangedEvent packet,
        in PlayerStatsSnapshot snapshot,
        CooldownEntry[][] sets)
    {
        foreach (CooldownEntry[] entries in sets)
        {
            CooldownRows columns = pool.Get();
            columns.CopyFrom(entries);
            PlayerStateSink.PopulatePlayerStatsChangedEvent(packet, in snapshot, columns);
            PlayerStateSink.ClearPlayerStatsRows(packet);
            pool.Return(columns);
        }
    }

    private static CooldownEntry[] Entries(int count, int seed = 1)
    {
        CooldownEntry[] entries = new CooldownEntry[count];
        for (int i = 0; i < count; i++)
        {
            entries[i] = new CooldownEntry((ushort)((seed * 10) + i + 1), (i + 1) * 0.75f);
        }

        return entries;
    }
}
