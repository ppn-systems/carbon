// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Scene;
using Carbon.Application.World.Replication.Visibility;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities.Presence;
using Carbon.Simulation.ECS;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class AoiReplicatorTests
{
    private const ulong Connection = 11UL;
    private const ulong ObserverNetId = 100UL;
    private const ulong MobNetId = 200UL;

    [Fact]
    public void ReplicateTo_EntityEntersView_StagesItsSpawnWithTheResolvedIdentity()
    {
        Harness h = new();
        _ = h.Simulation.SpawnNetworkEntity(MobNetId, new Vector2(50f, 0f), 9f);

        _ = h.Replicate();

        OutboundSpawn spawn = h.Outbound.Pending.Spawns.Should().ContainSingle().Subject;
        spawn.ConnectionId.Should().Be(Connection);
        spawn.Snapshot.NetworkId.Should().Be(MobNetId);
        spawn.Snapshot.Kind.Should().Be(EntityKind.Monster);
        spawn.Snapshot.Name.Should().Be("Slime");
        spawn.Snapshot.PositionX.Should().Be(50f);
        spawn.Snapshot.Radius.Should().Be(9f);
        h.Outbound.Pending.Despawns.Should().BeEmpty();
    }

    [Fact]
    public void ReplicateTo_DirtyVisibleEntity_SendsADeltaBatchAndNothingOnceFlagsAreCleared()
    {
        Harness h = new();
        Entity mob = h.Simulation.SpawnNetworkEntity(MobNetId, new Vector2(50f, 0f), 9f);
        _ = h.Replicate();
        h.Changes.ClearDirtyFlags();
        h.Outbound.Swap();

        h.Simulation.MarkDirty(mob, EntityDirtyMask.Health);
        _ = h.Replicate();

        OutboundDelta delta = h.Outbound.Pending.Deltas.Should().ContainSingle().Subject;
        delta.Count.Should().Be(1);
        h.Outbound.Pending.DeltaEntries[delta.Offset].NetworkId.Should().Be(MobNetId);

        h.Changes.ClearDirtyFlags();
        h.Outbound.Swap();
        EntityDirtyMask selfDirty = h.Replicate();
        selfDirty.Should().Be(EntityDirtyMask.None);
        h.Outbound.Pending.Deltas.Should().BeEmpty("nothing changed since the flags were cleared");
    }

    [Fact]
    public void ReplicateTo_VisibleEntityDespawned_StagesItsDespawn()
    {
        Harness h = new();
        Entity mob = h.Simulation.SpawnNetworkEntity(MobNetId, new Vector2(50f, 0f), 9f);
        _ = h.Replicate();
        h.Outbound.Swap();

        h.Simulation.DespawnEntity(mob);
        _ = h.Replicate();

        h.Outbound.Pending.Despawns.Should().ContainSingle()
            .Which.Should().Be(new OutboundDespawn(Connection, MobNetId));
    }

    [Fact]
    public void Track_AgainAfterReconnect_RespawnsEverythingInView()
    {
        Harness h = new();
        _ = h.Simulation.SpawnNetworkEntity(MobNetId, new Vector2(50f, 0f), 9f);
        _ = h.Replicate();
        h.Outbound.Swap();

        h.Replication.Track(Connection);
        _ = h.Replicate();

        h.Outbound.Pending.Spawns.Should().ContainSingle(s => s.Snapshot.NetworkId == MobNetId);
    }

    [Fact]
    public void Dispatch_TwoObserversFarApart_EachReceivesOnlyTheDeltasOfEntitiesInItsOwnView()
    {
        // Both observers are replicated into the same tick buffer, so their delta entries share one list and each
        // batch is a slice of it. A wrong offset or count would hand observer B the entities observer A sees.
        WorldSimulation simulation = new();
        OutboundTickBuffer outbound = new();
        EntityPicture picture = new(simulation, defaultRadius: 7f, _ => SpawnIdentity.Unknown);
        TickChanges changes = new(simulation, picture);
        AoiReplicator replication = new(simulation, outbound, new SpatialAoiTracker(768f), picture, changes, NoShots(simulation));
        const ulong connA = 21UL, connB = 22UL, observerA = 300UL, observerB = 301UL, mobNearA = 400UL, mobNearB = 401UL;
        Vector2 posA = Vector2.Zero;
        Vector2 posB = new(5_000f, 0f);
        Entity a = simulation.SpawnNetworkEntity(observerA, posA, 7f);
        Entity b = simulation.SpawnNetworkEntity(observerB, posB, 7f);
        Entity mobA = simulation.SpawnNetworkEntity(mobNearA, posA + new Vector2(50f, 0f), 9f);
        Entity mobB = simulation.SpawnNetworkEntity(mobNearB, posB + new Vector2(50f, 0f), 9f);
        replication.Track(connA);
        replication.Track(connB);
        ReplicateBoth();
        changes.ClearDirtyFlags();
        outbound.Swap();

        simulation.MarkDirty(mobA, EntityDirtyMask.Health);
        simulation.MarkDirty(mobB, EntityDirtyMask.Health);
        ReplicateBoth();
        outbound.Swap();
        RecordingOutboundSink sink = new();
        outbound.Dispatch(sink);

        sink.DeltaEntityIds.Where(d => d.ConnectionId == connA).Select(d => d.NetworkId).Should().Equal([mobNearA], "A sees only the mob next to it");
        sink.DeltaEntityIds.Where(d => d.ConnectionId == connB).Select(d => d.NetworkId).Should().Equal([mobNearB], "B must not receive A's view");

        void ReplicateBoth()
        {
            _ = replication.ReplicateTo(connA, observerA, a, posA, lastClientTick: 1U, serverTick: 9UL);
            _ = replication.ReplicateTo(connB, observerB, b, posB, lastClientTick: 1U, serverTick: 9UL);
        }
    }

    [Fact]
    public void ReplicateTo_BlindObserver_DropsAMonsterOutsideTheShrunkenViewAndSeesItAgainAfterwards()
    {
        Harness h = new();
        _ = h.Simulation.SpawnNetworkEntity(MobNetId, new Vector2(500f, 0f), 9f);
        _ = h.Replicate();
        h.Outbound.Pending.Spawns.Should().ContainSingle("500 is inside the 768 view");
        h.Outbound.Swap();
        StatusEffectBuffer statuses = h.Simulation.Entities.GetAttachmentStore<StatusEffectBuffer>().GetOrAdd(h.Observer, static () => new StatusEffectBuffer());
        StatusEffectCatalog catalog = StatusEffectLoader.ShippedDefaults();
        catalog.TryGetByKey("blindness", out StatusEffectDefinition blindness).Should().BeTrue();
        _ = statuses.ApplyOrRefresh(new StatusApplication(blindness, Entity.Null, StatusSource.Monster, 104).ToEffect(30, 0f));

        _ = h.Replicate();

        h.Outbound.Pending.Despawns.Should().ContainSingle(d => d.NetworkId == MobNetId, "blindness I halves the view: 500 is beyond 832 x 0.5");
        h.Outbound.Swap();
        statuses.Clear();
        _ = h.Replicate();
        h.Outbound.Pending.Spawns.Should().ContainSingle(s => s.Snapshot.NetworkId == MobNetId, "sight returns when the blindness ends");
    }

    [Fact]
    public void TryBuildSpawnSnapshot_UnknownNetworkId_Fails()
    {
        Harness h = new();

        h.Picture.TryBuildSpawnSnapshot(999UL, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData(new[] { 0 }, new[] { 0, 3, 15 })]
    [InlineData(new[] { 0, 2 }, new[] { 0, 2, 5, 17 })]
    public void A_body_at_rest_is_told_twice_more_and_then_no_more(int[] changes, int[] told)
    {
        Harness h = new();
        Entity mob = h.Simulation.SpawnNetworkEntity(MobNetId, new Vector2(50f, 0f), 9f);
        h.Settle();
        List<int> rows = [];

        for (int tick = 0; tick < 40; tick++)
        {
            if (changes.Contains(tick))
            {
                h.Simulation.MarkDirty(mob, EntityDirtyMask.Health);
            }

            _ = h.Replicate();
            if (h.Outbound.Pending.DeltaEntries.Count > 0)
            {
                rows.Add(tick);
            }

            h.EndTick();
        }

        rows.Should().Equal(told);
    }

    [Fact]
    public void A_repetition_owes_no_save()
    {
        Harness h = new();
        h.Settle();
        h.Simulation.MarkDirty(h.Observer, EntityDirtyMask.Transform);
        List<(int Tick, EntityDirtyMask Owed)> told = [];

        for (int tick = 0; tick < 20; tick++)
        {
            EntityDirtyMask owed = h.Replicate();
            if (h.Outbound.Pending.Deltas.Count > 0)
            {
                told.Add((tick, owed));
            }

            h.EndTick();
        }

        told.Should().Equal((0, EntityDirtyMask.Transform), (3, EntityDirtyMask.None), (15, EntityDirtyMask.None));
    }

    [Fact]
    public void A_change_after_a_repetition_of_the_same_tick_reaches_who_asks_next()
    {
        Harness h = new();
        Entity mob = h.Simulation.SpawnNetworkEntity(MobNetId, new Vector2(50f, 0f), 9f);
        h.Settle();
        h.Simulation.MarkDirty(mob, EntityDirtyMask.Health);
        _ = h.Replicate();
        h.EndTick();
        for (int tick = 1; tick < 3; tick++)
        {
            h.EndTick();
        }

        // Tick 3: one observer hears the repetition, then the body is healed, then the next one asks.
        h.Changes.TryGetRow(mob, MobNetId, out _).Should().BeTrue();
        h.Simulation.Entities.SetHealth(mob, new Carbon.Simulation.ECS.Components.HealthComponent(12f, 100f));
        h.Simulation.MarkDirty(mob, EntityDirtyMask.Health);

        h.Changes.TryGetRow(mob, MobNetId, out Carbon.Abstractions.World.Snapshots.Entities.EntityDeltaEntry row).Should().BeTrue();
        row.CurrentHealth.Should().Be(12f);
    }

    private static ShotSides NoShots(WorldSimulation simulation) => new(
        new ProjectileService(simulation, new ProjectileServiceTests.FakePhysics(), WorldLayers.Monster, new NetworkIds(1UL)),
        new PlayerRegistry());

    private sealed class Harness
    {
        public Harness()
        {
            this.Picture = new EntityPicture(
                this.Simulation,
                defaultRadius: 7f,
                netId => netId == MobNetId
                    ? SpawnIdentity.Unknown with { Kind = EntityKind.Monster, Name = "Slime" }
                    : SpawnIdentity.Unknown);
            this.Changes = new TickChanges(this.Simulation, this.Picture);
            this.Replication = new AoiReplicator(this.Simulation, this.Outbound, new SpatialAoiTracker(768f), this.Picture, this.Changes, NoShots(this.Simulation));
            this.Observer = this.Simulation.SpawnNetworkEntity(ObserverNetId, Vector2.Zero, 7f);
            this.Replication.Track(Connection);
        }

        public WorldSimulation Simulation { get; } = new();

        public OutboundTickBuffer Outbound { get; } = new();

        public AoiReplicator Replication { get; }

        public EntityPicture Picture { get; }

        public TickChanges Changes { get; }

        public Entity Observer { get; }

        /// <summary>Ends a tick as the world does.</summary>
        public void EndTick()
        {
            this.Changes.ClearDirtyFlags();
            this.Outbound.Pending.Clear();
        }

        /// <summary>Runs ticks until what the spawns left dirty has been said for the last time.</summary>
        public void Settle()
        {
            for (int i = 0; i < 40; i++)
            {
                _ = this.Replicate();
                this.EndTick();
            }
        }

        public EntityDirtyMask Replicate() =>
            this.Replication.ReplicateTo(Connection, ObserverNetId, this.Observer, Vector2.Zero, lastClientTick: 3U, serverTick: 7UL);
    }
}
