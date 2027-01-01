// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Visibility;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Hosting.Networking.Columns;
using Carbon.Hosting.Networking.Sinks.Replication;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What a body did last is heard even when the batch that said it is lost (ADR-169): from the server's replication,
/// through a link that drops one batch, to the view the client draws.
/// </summary>
public sealed class LostBatchTests
{
    [Fact]
    public async Task A_monster_that_stops_in_a_lost_batch_stands_still()
    {
        Link link = new();
        link.Tick();
        link.Simulation.Entities.SetVelocity(link.Monster, new Velocity2D(30f, 0f, 0f));
        link.Simulation.MarkDirty(link.Monster, EntityDirtyMask.Transform);
        link.Tick();
        link.Seen.Velocity.X.Should().BeGreaterThan(0f, "it is seen to walk");

        link.Simulation.Entities.SetVelocity(link.Monster, new Velocity2D(0f, 0f, 0f));
        link.Simulation.MarkDirty(link.Monster, EntityDirtyMask.Transform);
        link.Tick(lost: true);
        for (int i = 0; i < 20; i++)
        {
            link.Tick();
        }

        link.Seen.Velocity.Should().Be(Vector2.Zero);
        await link.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task A_sign_that_ends_in_a_lost_batch_goes()
    {
        Link link = new();
        link.Tick();
        StatusEffectBuffer statuses = link.Simulation.Entities.GetAttachmentStore<StatusEffectBuffer>().GetOrAdd(link.Monster, static () => new StatusEffectBuffer());
        StatusEffectLoader.ShippedDefaults().TryGetByKey("burning", out StatusEffectDefinition burning).Should().BeTrue();
        _ = statuses.ApplyOrRefresh(new StatusApplication(burning, Entity.Null, StatusSource.Monster, 0).ToEffect(30, 0f));
        link.Simulation.MarkDirty(link.Monster, EntityDirtyMask.Health);
        link.Tick();
        link.Seen.VisualEffects.Should().HaveFlag(ActorVisualEffectMask.Burning);

        statuses.Clear();
        link.Simulation.MarkDirty(link.Monster, EntityDirtyMask.Health);
        link.Tick(lost: true);
        for (int i = 0; i < 20; i++)
        {
            link.Tick();
        }

        link.Seen.VisualEffects.Should().Be(ActorVisualEffectMask.None);
        await link.DisposeAsync().ConfigureAwait(true);
    }

    /// <summary>One observer's replication of one monster, and the client that hears it.</summary>
    private sealed class Link : IAsyncDisposable
    {
        private const ulong Connection = 1UL;
        private const ulong Observer = 10UL;
        private const ulong MonsterId = 20UL;

        private readonly OutboundTickBuffer _outbound = new();
        private readonly TickChanges _changes;
        private readonly AoiReplicator _replication;
        private readonly Entity _observer;
        private readonly MultiplayerSession _client = new(new ServerOptions(), new PathOptions());
        private readonly Sink _sink;
        private ulong _tick;

        public Link()
        {
            EntityPicture picture = new(this.Simulation, defaultRadius: 7f, _ => SpawnIdentity.Unknown with { Kind = EntityKind.Monster });
            _changes = new TickChanges(this.Simulation, picture);
            ShotSides sides = new(
                new ProjectileService(this.Simulation, new ChunkWorld2D(new ProceduralWorldGenerator(1UL), 32f).Physics, WorldLayers.Monster, new NetworkIds(1000UL)),
                new PlayerRegistry());
            _replication = new AoiReplicator(this.Simulation, _outbound, new SpatialAoiTracker(768f), picture, _changes, sides);
            _observer = this.Simulation.SpawnNetworkEntity(Observer, Vector2.Zero, 7f);
            this.Monster = this.Simulation.SpawnNetworkEntity(MonsterId, new Vector2(50f, 0f), 9f);
            _replication.Track(Connection);
            _client.ReplicatedWorld.Simulation = new WorldSimulation(tickRate: 30);
            _sink = new Sink(_client.Feature<RemoteEntitySession>());
        }

        public WorldSimulation Simulation { get; } = new();

        public Entity Monster { get; }

        public RemoteEntityView Seen => _client.RemoteEntities.Single();

        public void Tick(bool lost = false)
        {
            _sink.Lost = lost;
            _ = _replication.ReplicateTo(Connection, Observer, _observer, Vector2.Zero, lastClientTick: 1U, serverTick: ++_tick);
            _changes.ClearDirtyFlags();
            _outbound.Swap();
            _outbound.Dispatch(_sink);
            _client.Update(1.0 / 30.0, Vector2.Zero, sprint: false);
        }

        public ValueTask DisposeAsync() => _client.DisposeAsync();
    }

    /// <summary>Writes the packets the host writes and hands them to the client, unless the batch is lost.</summary>
    private sealed class Sink(RemoteEntitySession client) : TestSinks
    {
        public bool Lost { get; set; }

        public override void SendEntityEnteredViewEvent(ulong connectionId, in EntitySpawnSnapshot spawn)
        {
            using EntityEnteredViewEvent packet = new();
            EntityPackets.Fill(packet, in spawn);
            client.OnEntityEnteredViewEvent(packet);
        }

        public override void SendEntityDeltaBatchEvent(ulong connectionId, ulong serverTick, uint lastProcessedClientTick, float selfX, float selfY, ReadOnlySpan<EntityDeltaEntry> entries)
        {
            if (this.Lost)
            {
                return;
            }

            DeltaColumns columns = new();
            columns.CopyFrom(entries);
            using EntityDeltaBatchEvent packet = new();
            DeltaHead head = new(serverTick, lastProcessedClientTick, selfX, selfY);
            EntityDeltaPacket.Populate(packet, in head, columns);
            client.OnEntityDeltaBatchEvent(packet);
        }
    }
}
