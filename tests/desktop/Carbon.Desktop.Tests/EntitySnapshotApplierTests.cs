// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Networking.Core.Entities;
using Carbon.Desktop.Networking.Replication;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Characterizes the spawn and delta-batch handling that used to live in <c>MultiplayerSession.Packets</c>.</summary>
public sealed class EntitySnapshotApplierTests
{
    private const ulong LocalId = 1UL;
    private readonly EntityRoster _roster = new(new Lock());
    private readonly HeroVitals _local = new();

    [Fact]
    public void Came_NewEntity_AddsItWithAFirstSnapshotAtServerTime()
    {
        RemoteEntityState wolf = Spawned(42UL, new Vector2(10f, 20f));

        _roster.Came(wolf, serverTime: 3.0, player: default);

        this.Figure(42UL).Should().BeSameAs(wolf);
        wolf.Motion.PathPoints.Should().Be(1);
        wolf.Motion.Sample(3.0).Position.Should().Be(new Vector2(10f, 20f));
    }

    [Fact]
    public void Came_ResentSpawn_ReplacesTheEntityButKeepsItsFadeInAge()
    {
        RemoteEntityState first = Spawned(42UL, Vector2.Zero);
        _roster.Came(first, serverTime: 1.0, player: default);
        first.Advance(0.8f);
        RemoteEntityState again = Spawned(42UL, new Vector2(5f, 5f));

        _roster.Came(again, serverTime: 2.0, player: default);

        this.Figure(42UL).Should().BeSameAs(again);
        again.SpawnAgeSeconds.Should().Be(0.8f, "a re-sent spawn must not restart the fade-in");
    }

    [Fact]
    public void ApplyDeltaBatch_LocalRowSetsHealth_KnownRemoteMoves_UnknownIsSkipped()
    {
        RemoteEntityState wolf = Spawned(42UL, Vector2.Zero);
        _roster.Came(wolf, serverTime: 0.0, player: default);
        using EntityDeltaBatchEvent batch = new()
        {
            NetworkIds = new ulong[] { LocalId, 42UL, 77UL },
            PositionsX = new float[] { 1f, 30f, 50f },
            PositionsY = new float[] { 2f, 40f, 60f },
            VelocitiesX = new float[] { 0f, 0f, 0f },
            VelocitiesY = new float[] { 0f, 0f, 0f },
            CurrentHealths = new float[] { 55f, 12f, 9f },
        };

        EntitySnapshotApplier.ApplyDeltaBatch(batch, snapshotTime: 4.0, LocalId, _local, _roster);

        _local.Health.Should().Be(55f, "the local player's row carries its authoritative health");
        wolf.Motion.Position.Should().Be(new Vector2(30f, 40f));
        wolf.CurrentHealth.Should().Be(12f);
        _roster.TryGet(77UL, out _).Should().BeFalse("a delta never creates an entity; only a spawn does");
    }

    // The server cuts a crowd's delta into several batches of one tick; the own row can be in any of them.
    [Fact]
    public void ApplyDeltaBatch_SeveralSlicesOfOneTick_AppliesEveryRow()
    {
        const int Rows = 200;
        const int RowsPerSlice = 32;
        for (int i = 0; i < Rows; i++)
        {
            _roster.Came(Spawned((ulong)i + 2, Vector2.Zero), serverTime: 0.0, player: default);
        }

        for (int start = 0; start <= Rows; start += RowsPerSlice)
        {
            int length = Math.Min(RowsPerSlice, Rows + 1 - start);
            ulong[] ids = new ulong[length];
            float[] positions = new float[length];
            float[] velocities = new float[length];
            float[] healths = new float[length];
            for (int i = 0; i < length; i++)
            {
                // The last row of the tick is the local player's.
                int row = start + i;
                ids[i] = row == Rows ? LocalId : (ulong)row + 2;
                positions[i] = row + 1;
                healths[i] = row == Rows ? 55f : 12f;
            }

            using EntityDeltaBatchEvent slice = new()
            {
                ServerTick = 120UL,
                NetworkIds = ids,
                PositionsX = positions,
                PositionsY = positions,
                VelocitiesX = velocities,
                VelocitiesY = velocities,
                CurrentHealths = healths,
            };

            EntitySnapshotApplier.ApplyDeltaBatch(slice, snapshotTime: 4.0, LocalId, _local, _roster);
        }

        _local.Health.Should().Be(55f);
        for (int i = 0; i < Rows; i++)
        {
            RemoteEntityState remote = this.Figure((ulong)i + 2);
            remote.Motion.Position.Should().Be(new Vector2(i + 1, i + 1), "a later slice of the same tick does not replace an earlier one");
            remote.CurrentHealth.Should().Be(12f);
        }
    }

    private RemoteEntityState Figure(ulong networkId)
    {
        _roster.TryGet(networkId, out RemoteEntityState? figure).Should().BeTrue();
        return figure!;
    }

    private static RemoteEntityState Spawned(ulong networkId, Vector2 position)
    {
        using EntityEnteredViewEvent spawn = new()
        {
            NetworkId = networkId,
            Kind = EntityKind.Monster,
            PositionX = position.X,
            PositionY = position.Y,
            MaxHealth = 100f,
            CurrentHealth = 100f,
        };
        return RemoteEntityState.FromSpawn(spawn, null);
    }
}
