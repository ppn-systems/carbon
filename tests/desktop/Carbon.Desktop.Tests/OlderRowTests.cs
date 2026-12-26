// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.World;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>An older word is not heard (ADR-169): a row older than the last one taken for a figure changes nothing of it.</summary>
public sealed class OlderRowTests
{
    private const ulong Ann = 700UL;
    private const ulong Bo = 701UL;

    // The hero has no number before it enters a world.
    private const ulong Own = 0UL;

    // The number the hero is given by a journey.
    private const ulong Travelled = 10UL;

    [Fact]
    public async Task An_older_row_changes_nothing()
    {
        Client client = new(Ann);
        client.Hear(60UL, new Row(Ann, 20f, 30f, ActorVisualEffectMask.Burning), new Row(Own, 50f));

        client.Hear(59UL, new Row(Ann, 5f, 0f), new Row(Own, 10f));

        RemoteEntityView ann = client.Of(Ann);
        ann.CurrentHealth.Should().Be(20f);
        ann.VisualEffects.Should().Be(ActorVisualEffectMask.Burning);
        ann.Velocity.X.Should().BeGreaterThan(20f, "the older row stopped it");
        client.Session.LocalPlayerHealth.Should().Be(50f, "the own health refuses in the same way");
        client.CorrectionX.Should().Be(60f, "and so does the correction");
        await client.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task Two_slices_of_one_tick_both_count()
    {
        Client client = new(Ann, Bo);
        client.Hear(60UL, new Row(Ann, 20f));
        client.Hear(60UL, new Row(Bo, 25f));
        client.Hear(60UL, new Row(Ann, 18f));

        client.Of(Ann).CurrentHealth.Should().Be(18f);
        client.Of(Bo).CurrentHealth.Should().Be(25f);
        await client.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task An_older_batch_still_tells_of_a_figure_the_newer_one_leaves_out()
    {
        Client client = new(Ann, Bo);
        client.Hear(61UL, new Row(Ann, 20f));

        client.Hear(60UL, new Row(Ann, 5f), new Row(Bo, 25f));

        client.Of(Ann).CurrentHealth.Should().Be(20f);
        client.Of(Bo).CurrentHealth.Should().Be(25f);
        await client.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task The_first_row_after_a_spawn_counts()
    {
        Client client = new(Ann);
        client.Hear(500UL, new Row(Ann, 20f));
        client.Spawn(Bo);

        // A spawn carries no tick: the first row of the figure counts, whatever time the client has seen.
        client.Hear(10UL, new Row(Bo, 25f));

        client.Of(Bo).CurrentHealth.Should().Be(25f);

        client.Spawn(Ann);
        client.Hear(499UL, new Row(Ann, 1f));
        client.Of(Ann).CurrentHealth.Should().Be(30f, "a figure told again remembers the last row it took");
        await client.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task After_a_journey_a_lower_tick_counts()
    {
        Client client = new(Ann);
        client.Hear(500UL, new Row(Ann, 20f), new Row(Own, 50f));

        client.Journey();
        client.Spawn(Ann);
        client.Hear(3UL, new Row(Ann, 12f), new Row(Travelled, 40f));

        client.Of(Ann).CurrentHealth.Should().Be(12f);
        client.Session.LocalPlayerHealth.Should().Be(40f);
        client.CorrectionX.Should().Be(3f);
        await client.DisposeAsync().ConfigureAwait(true);
    }

    private readonly record struct Row(ulong Id, float Health, float VelocityX = 0f, ActorVisualEffectMask Effects = ActorVisualEffectMask.None);

    private sealed class Client
    {
        private readonly RemoteEntitySession _remotes;

        public Client(params ulong[] figures)
        {
            this.Session = new MultiplayerSession(new ServerOptions(), new PathOptions());
            this.Session.ReplicatedWorld.Simulation = new WorldSimulation(tickRate: 30);
            _remotes = this.Session.Feature<RemoteEntitySession>();
            foreach (ulong figure in figures)
            {
                this.Spawn(figure);
            }
        }

        public MultiplayerSession Session { get; }

        /// <summary>Gets where the server last said the hero stands: each batch says its tick.</summary>
        public float CorrectionX => ((PendingCorrection)typeof(MultiplayerSession)
            .GetField("_correction", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(this.Session)!).Position.X;

        public void Spawn(ulong id)
        {
            using EntitySpawn spawn = new() { NetworkId = id, Kind = EntityKind.Player, Name = "other", Radius = 8f, CurrentHealth = 30f, MaxHealth = 30f };
            _remotes.OnEntitySpawn(spawn);
        }

        public void Hear(ulong tick, params Row[] rows)
        {
            using EntityDeltaBatch batch = new()
            {
                ServerTick = tick,
                SelfPositionX = tick,
                NetworkIds = rows.Select(r => r.Id).ToArray(),
                PositionsX = rows.Select(_ => 0f).ToArray(),
                PositionsY = rows.Select(_ => 0f).ToArray(),
                VelocitiesX = rows.Select(r => r.VelocityX).ToArray(),
                VelocitiesY = rows.Select(_ => 0f).ToArray(),
                CurrentHealths = rows.Select(r => r.Health).ToArray(),
                VisualEffects = rows.Select(r => (ushort)r.Effects).ToArray(),
            };
            _remotes.OnEntityDeltaBatch(batch);
        }

        public RemoteEntityView Of(ulong id) => this.Session.RemoteEntities.Single(v => v.NetworkId == id);

        public void Journey()
        {
            // A zone is built from the synced structures.
            this.Session.Feature<GameConfigSession>().Apply(SyncedStructureCatalogTests.Catalog(2, SyncedStructureCatalogTests.ShippedJson()));
            using WorldZoneTransfer transfer = new()
            {
                PlayerNetworkId = Travelled,
                WorldId = "cave_1",
                WorldKind = WorldKind.Dungeon,
                GeneratorKind = "cavern",
                WorldSeed = 1337UL,
                Frequency = 0.02f,
            };
            this.Session.Feature<WorldJourney>().OnWorldZoneTransfer(transfer);
            this.Session.ReplicatedWorld.Drain(this.Session);
        }

        public ValueTask DisposeAsync() => this.Session.DisposeAsync();
    }
}
