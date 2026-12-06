// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Concurrent;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Replication;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Characterizes the spawn and delta-batch handling that used to live in <c>MultiplayerSession.Packets</c>.</summary>
public sealed class EntitySnapshotApplierTests
{
    private const ulong LocalId = 1UL;
    private readonly ConcurrentDictionary<ulong, RemoteEntityState> _remotes = new();
    private readonly LocalPlayerState _local = new();

    [Fact]
    public void ApplySpawn_NewEntity_AddsItWithAFirstSnapshotAtServerTime()
    {
        RemoteEntityState wolf = Spawned(42UL, new Vector2(10f, 20f));

        EntitySnapshotApplier.ApplySpawn(wolf, latestServerTime: 3.0, _remotes);

        _remotes.Should().ContainKey(42UL).WhoseValue.Should().BeSameAs(wolf);
        wolf.Interpolation.Count.Should().Be(1);
        wolf.Interpolation.Sample(3.0).Position.Should().Be(new Vector2(10f, 20f));
    }

    [Fact]
    public void ApplySpawn_ResentSpawn_ReplacesTheEntityButKeepsItsFadeInAge()
    {
        RemoteEntityState first = Spawned(42UL, Vector2.Zero);
        EntitySnapshotApplier.ApplySpawn(first, 1.0, _remotes);
        first.SpawnAgeSeconds = 0.8f;
        RemoteEntityState again = Spawned(42UL, new Vector2(5f, 5f));

        EntitySnapshotApplier.ApplySpawn(again, 2.0, _remotes);

        _remotes[42UL].Should().BeSameAs(again);
        again.SpawnAgeSeconds.Should().Be(0.8f, "a re-sent spawn must not restart the fade-in");
    }

    [Fact]
    public void ApplyDeltaBatch_LocalRowSetsHealth_KnownRemoteMoves_UnknownIsSkipped()
    {
        RemoteEntityState wolf = Spawned(42UL, Vector2.Zero);
        EntitySnapshotApplier.ApplySpawn(wolf, 0.0, _remotes);
        using EntityDeltaBatch batch = new()
        {
            NetworkIds = new ulong[] { LocalId, 42UL, 77UL },
            PositionsX = new float[] { 1f, 30f, 50f },
            PositionsY = new float[] { 2f, 40f, 60f },
            VelocitiesX = new float[] { 0f, 0f, 0f },
            VelocitiesY = new float[] { 0f, 0f, 0f },
            CurrentHealths = new float[] { 55f, 12f, 9f },
        };

        EntitySnapshotApplier.ApplyDeltaBatch(batch, snapshotTime: 4.0, LocalId, _local, _remotes);

        _local.Health.Should().Be(55f, "the local player's row carries its authoritative health");
        wolf.Position.Should().Be(new Vector2(30f, 40f));
        wolf.CurrentHealth.Should().Be(12f);
        _remotes.Should().NotContainKey(77UL, "a delta never creates an entity; only a spawn does");
    }

    private static RemoteEntityState Spawned(ulong networkId, Vector2 position)
    {
        using EntitySpawn spawn = new()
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
