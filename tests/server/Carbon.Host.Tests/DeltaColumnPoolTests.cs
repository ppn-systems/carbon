// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Runtime.Networking.Columns;
using Carbon.Runtime.Networking.Sinks.Replication;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Framework.Memory.Objects;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>
/// Audit round 2, PERF-3: <see cref="DeltaColumns"/> uses Nalix <see cref="TypedObjectPool{T}"/> with
/// <see cref="Nalix.Abstractions.IPoolable"/> and <see cref="Nalix.Abstractions.IPoolStateTracked"/>, exposing exact-length
/// <see cref="ReadOnlyMemory{T}"/> slices so stable and varying AoI counts allocate nothing in steady state.
/// </summary>
public sealed class DeltaColumnPoolTests(ITestOutputHelper output)
{
    [Fact]
    public void CopyFrom_CopiesEveryEntryIntoExactLengthSlices()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<DeltaColumns> pool = manager.GetTypedPool<DeltaColumns>();
        EntityDeltaEntry[] entries = Entries(3);

        DeltaColumns columns = pool.Get();
        columns.CopyFrom(entries);

        columns.Count.Should().Be(3, "slices must match the active entry count");
        columns.Ids.ToArray().Should().Equal(entries[0].NetworkId, entries[1].NetworkId, entries[2].NetworkId);
        columns.PositionsX.Span[1].Should().Be(entries[1].PositionX);
        columns.PositionsY.Span[1].Should().Be(entries[1].PositionY);
        columns.VelocitiesX.Span[2].Should().Be(entries[2].VelocityX);
        columns.VelocitiesY.Span[0].Should().Be(entries[0].VelocityY);
        columns.Healths.Span[2].Should().Be(entries[2].CurrentHealth);
        columns.VisualEffects.Span[1].Should().Be(entries[1].VisualEffects);
        pool.Return(columns);
    }

#pragma warning disable NALIX121 // Intentional pool reuse and double-return assertions under test.
    [Fact]
    public void Return_ThenGetForDifferentCountWithinCapacity_ReusesInstanceAndShrinksSlices()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<DeltaColumns> pool = manager.GetTypedPool<DeltaColumns>();

        DeltaColumns first = pool.Get();
        first.CopyFrom(Entries(5));
        int initialCapacity = first.Capacity;
        pool.Return(first);

        DeltaColumns second = pool.Get();
        second.CopyFrom(Entries(6, seed: 9));

        second.Should().BeSameAs(first);
        second.Capacity.Should().Be(initialCapacity, "power-of-2 capacity absorbs count growth without reallocating");
        second.Count.Should().Be(6);
        second.Ids.Span[0].Should().Be(Entries(6, seed: 9)[0].NetworkId);

        pool.Return(second);
        DeltaColumns smaller = pool.Get();
        smaller.CopyFrom(Entries(2, seed: 3));
        smaller.Count.Should().Be(2);
        smaller.Ids.Length.Should().Be(2);
        pool.Return(smaller);
    }

    [Fact]
    public void ResetForPool_OversizedColumns_ReleasesOversizedBackingArrays()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<DeltaColumns> pool = manager.GetTypedPool<DeltaColumns>();

        DeltaColumns large = pool.Get();
        large.CopyFrom(Entries(DeltaColumns.MaxRetainedCapacity + 64));
        large.Capacity.Should().BeGreaterThan(DeltaColumns.MaxRetainedCapacity);

        pool.Return(large);

        DeltaColumns reused = pool.Get();
        reused.Should().BeSameAs(large);
        reused.Count.Should().Be(0);
        reused.Capacity.Should().Be(0, "outlier capacity above MaxRetainedCapacity is dropped on ResetForPool");
        pool.Return(reused);
    }

    [Fact]
    public void Return_SameInstanceTwice_IsRejectedByNalixPoolStateTracking()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<DeltaColumns> pool = manager.GetTypedPool<DeltaColumns>();

        DeltaColumns instance = pool.Get();
        pool.Return(instance);
        pool.Return(instance);

        DeltaColumns a = pool.Get();
        DeltaColumns b = pool.Get();
        b.Should().NotBeSameAs(a, "duplicate Return must be rejected by IPoolStateTracked");
        pool.Return(a);
        pool.Return(b);
    }
#pragma warning restore NALIX121

    [Fact]
    public void PopulatedPacket_FromPooledColumns_SerializesLikeFreshArrays()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<DeltaColumns> pool = manager.GetTypedPool<DeltaColumns>();
        EntityDeltaEntry[] entries = Entries(4);

        DeltaColumns warmup = pool.Get();
        warmup.CopyFrom(Entries(4, seed: 3));
        pool.Return(warmup);

        DeltaColumns columns = pool.Get();
        columns.CopyFrom(entries);

        using EntityDeltaBatchEvent pooled = new();
        EntityDeltaPacket.Populate(pooled, new DeltaHead(42UL, 7U, 1f, 2f), columns);
        using EntityDeltaBatchEvent fresh = new()
        {
            ServerTick = 42UL,
            LastProcessedClientTick = 7U,
            SelfPositionX = 1f,
            SelfPositionY = 2f,
            NetworkIds = Array.ConvertAll(entries, e => e.NetworkId),
            PositionsX = Array.ConvertAll(entries, e => e.PositionX),
            PositionsY = Array.ConvertAll(entries, e => e.PositionY),
            VelocitiesX = Array.ConvertAll(entries, e => e.VelocityX),
            VelocitiesY = Array.ConvertAll(entries, e => e.VelocityY),
            CurrentHealths = Array.ConvertAll(entries, e => e.CurrentHealth),
            JumpHeights = Array.ConvertAll(entries, e => e.JumpHeight),
            VisualEffects = Array.ConvertAll(entries, e => e.VisualEffects),
        };

        Serialize(pooled).Should().Equal(Serialize(fresh), "pooling must not change a single byte on the wire");
        pool.Return(columns);
    }

    [Fact]
    public void PopulateEntityDeltaBatch_EachEntity_CostsOnlyItsIdPositionVelocityHealthAndJumpHeight()
    {
        // ADR-038 batch 3 + ADR-049 + ADR-067: no per-entity dirty-mask byte; columns pack ID, XY, VelXY, Health, JumpHeight, VisualEffects.
        using ObjectPoolManager manager = new();
        TypedObjectPool<DeltaColumns> pool = manager.GetTypedPool<DeltaColumns>();
        DeltaColumns columns = pool.Get();
        columns.CopyFrom(Entries(3));

        using EntityDeltaBatchEvent none = new();
        using EntityDeltaBatchEvent three = new();
        EntityDeltaPacket.Populate(none, new DeltaHead(1UL, 1U, 0f, 0f), DeltaColumns.Empty);
        EntityDeltaPacket.Populate(three, new DeltaHead(1UL, 1U, 0f, 0f), columns);

        (Serialize(three).Length - Serialize(none).Length).Should().Be(3 * (sizeof(ulong) + (6 * sizeof(float)) + sizeof(ushort)));
        pool.Return(columns);
    }

    [Fact]
    public void ClearColumns_AfterSend_LeavesNoReferenceToPooledArrays()
    {
        using ObjectPoolManager manager = new();
        TypedObjectPool<DeltaColumns> pool = manager.GetTypedPool<DeltaColumns>();
        DeltaColumns columns = pool.Get();
        columns.CopyFrom(Entries(3));

        using EntityDeltaBatchEvent packet = new();
        EntityDeltaPacket.Populate(packet, new DeltaHead(1UL, 1U, 0f, 0f), columns);

        EntityDeltaPacket.Clear(packet);

        packet.NetworkIds.IsEmpty.Should().BeTrue();
        packet.CurrentHealths.IsEmpty.Should().BeTrue();
        packet.JumpHeights.IsEmpty.Should().BeTrue();
        packet.VisualEffects.IsEmpty.Should().BeTrue();
        pool.Return(columns);
    }

    [Fact]
    public void RentPopulateReturn_SteadyStateAoi_AllocatesNothing()
    {
        // AGENTS.md rule 4: one delta batch per observer per tick. Varying counts still reuse the same pooled instance.
        using ObjectPoolManager manager = new();
        TypedObjectPool<DeltaColumns> pool = manager.GetTypedPool<DeltaColumns>();
        using EntityDeltaBatchEvent packet = new();
        EntityDeltaEntry[][] observers = [Entries(12), Entries(40), Entries(40), Entries(73)];

        AllocationResult window = AllocationProbe.Measure(1_000, warmupIterations: 1_000, tick => SendOnce(pool, packet, observers));
        output.WriteLine($"4 batches per iteration: {window}");

        window.Bytes.Should().Be(0, $"steady-state delta batches must reuse their columns ({window})");
    }

    private static void SendOnce(TypedObjectPool<DeltaColumns> pool, EntityDeltaBatchEvent packet, EntityDeltaEntry[][] observers)
    {
        foreach (EntityDeltaEntry[] entries in observers)
        {
            DeltaColumns columns = pool.Get();
            columns.CopyFrom(entries);
            EntityDeltaPacket.Populate(packet, new DeltaHead(1UL, 1U, 0f, 0f), columns);
            EntityDeltaPacket.Clear(packet);
            pool.Return(columns);
        }
    }

    private static byte[] Serialize(EntityDeltaBatchEvent packet)
    {
        byte[] buffer = new byte[packet.Length];
        int written = packet.Serialize(buffer);
        return buffer.AsSpan(0, written).ToArray();
    }

    private static EntityDeltaEntry[] Entries(int count, int seed = 1)
    {
        EntityDeltaEntry[] entries = new EntityDeltaEntry[count];
        for (int i = 0; i < count; i++)
        {
            int v = (seed * 1_000) + i;
            entries[i] = new EntityDeltaEntry((ulong)v, v * 1.5f, v * -2f, v * 0.25f, v * -0.5f, 100f - i, (i & 1) == 0 ? 12.5f : 0f, (ushort)(i & 0x3FF));
        }

        return entries;
    }
}
