// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.S2C;
using Carbon.Host.Networking;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Framework.Memory.Objects;
using Xunit;
using Xunit.Abstractions;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Host.Networking.Columns;

namespace Carbon.Host.Tests;

/// <summary>
/// <see cref="CooldownColumns"/> uses Nalix <see cref="TypedObjectPool{T}"/> with
/// <see cref="Nalix.Abstractions.IPoolable"/> and <see cref="Nalix.Abstractions.IPoolStateTracked"/>, exposing exact-length
/// <see cref="ReadOnlyMemory{T}"/> slices so 3Hz <c>PlayerStatsSync</c> cooldown dispatches allocate nothing in steady state.
/// </summary>
public sealed class CooldownColumnPoolTests(ITestOutputHelper output)
{
    [Fact]
    public void CopyFrom_CopiesEveryEntryIntoExactLengthSlices()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<CooldownColumns> pool = manager.GetTypedPool<CooldownColumns>();
        CooldownEntry[] entries = Entries(3);

        CooldownColumns columns = pool.Get();
        columns.CopyFrom(entries);

        columns.Count.Should().Be(3);
        columns.SkillIds.ToArray().Should().Equal(entries[0].SkillId, entries[1].SkillId, entries[2].SkillId);
        columns.RemainingSeconds.ToArray().Should().Equal(entries[0].RemainingSeconds, entries[1].RemainingSeconds, entries[2].RemainingSeconds);
        pool.Return(columns);
    }

#pragma warning disable NALIX121 // Intentional pool reuse and double-return assertions under test.
    [Fact]
    public void Return_ThenGetForDifferentCountWithinCapacity_ReusesInstanceAndShrinksSlices()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<CooldownColumns> pool = manager.GetTypedPool<CooldownColumns>();

        CooldownColumns first = pool.Get();
        first.CopyFrom(Entries(3));
        int initialCapacity = first.Capacity;
        pool.Return(first);

        CooldownColumns second = pool.Get();
        second.CopyFrom(Entries(5, seed: 7));

        second.Should().BeSameAs(first);
        second.Capacity.Should().Be(initialCapacity);
        second.Count.Should().Be(5);
        second.SkillIds.Span[0].Should().Be(Entries(5, seed: 7)[0].SkillId);
        pool.Return(second);
    }

    [Fact]
    public void ResetForPool_OversizedColumns_ReleasesOversizedBackingArrays()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<CooldownColumns> pool = manager.GetTypedPool<CooldownColumns>();

        CooldownColumns large = pool.Get();
        large.CopyFrom(Entries(CooldownColumns.MaxRetainedCapacity + 16));
        large.Capacity.Should().BeGreaterThan(CooldownColumns.MaxRetainedCapacity);

        pool.Return(large);

        CooldownColumns reused = pool.Get();
        reused.Should().BeSameAs(large);
        reused.Count.Should().Be(0);
        reused.Capacity.Should().Be(0);
        pool.Return(reused);
    }

    [Fact]
    public void Return_SameInstanceTwice_IsRejectedByNalixPoolStateTracking()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<CooldownColumns> pool = manager.GetTypedPool<CooldownColumns>();

        CooldownColumns instance = pool.Get();
        pool.Return(instance);
        pool.Return(instance);

        CooldownColumns a = pool.Get();
        CooldownColumns b = pool.Get();
        b.Should().NotBeSameAs(a);
        pool.Return(a);
        pool.Return(b);
    }
#pragma warning restore NALIX121

    [Fact]
    public void PopulateAndClear_SteadyState_AllocatesNothing()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<CooldownColumns> pool = manager.GetTypedPool<CooldownColumns>();
        using PlayerStatsSync packet = new();
        PlayerStatsSnapshot snapshot = new(
            Level: 4,
            Experience: 210,
            XpToNextLevel: 325,
            CurrentHealth: 100f,
            MaxHealth: 150f,
            CurrentMana: 80f,
            MaxMana: 100f,
            CurrentStamina: 90f,
            MaxStamina: 100f,
            Defense: 12f,
            LeveledUp: false,
            Traits: default,
            UnlockedSkillMask: default,
            UnspentStatPoints: 0,
            UnspentSkillPoints: 0,
            ProgressionBlob: ReadOnlyMemory<byte>.Empty);
        CooldownEntry[][] sets = [Entries(2), Entries(4), Entries(1), Entries(6)];

        AllocationResult window = AllocationProbe.Measure(1_000, warmupIterations: 1_000, _ => SendOnce(pool, packet, in snapshot, sets));
        output.WriteLine($"4 syncs per iteration: {window}");

        window.Bytes.Should().Be(0, $"steady-state PlayerStatsSync cooldowns must allocate nothing ({window})");
    }

    private static void SendOnce(
        TypedObjectPool<CooldownColumns> pool,
        PlayerStatsSync packet,
        in PlayerStatsSnapshot snapshot,
        CooldownEntry[][] sets)
    {
        foreach (CooldownEntry[] entries in sets)
        {
            CooldownColumns columns = pool.Get();
            columns.CopyFrom(entries);
            WorldOutboundSink.PopulatePlayerStatsSync(packet, in snapshot, columns);
            WorldOutboundSink.ClearPlayerStatsColumns(packet);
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
