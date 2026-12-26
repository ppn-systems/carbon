// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Commerce;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Festivals;
using Carbon.Desktop.Rendering.World.Passes;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What is drawn on and around an actor sits where the actor is drawn (prompt 120).</summary>
public sealed class ActorPlacementTests : IAsyncDisposable
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const ushort Slime = 101;
    private const float Tile = 32f;

    private static readonly VectorArtLibrary s_art =
        VectorArtLibrary.LoadOrDefault() ?? throw new InvalidOperationException("resources/art must be available");

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly MultiplayerSession _session = new(new ServerOptions(), new PathOptions());

    public async ValueTask DisposeAsync()
    {
        this._device.Dispose();
        await this._session.DisposeAsync().ConfigureAwait(false);
    }

    [Theory]
    [InlineData(MonsterRank.Normal)]
    [InlineData(MonsterRank.Elite)]
    public void FestivalHat_SitsOnTheHead(MonsterRank rank)
    {
        using SeasonStatus christmas = new() { Season = SeasonKind.Christmas };
        ((SeasonSession)this.SessionField("_season")).OnStatus(christmas);
        ushort costume = this._session.Season.Festivals.Get(SeasonKind.Christmas)!.CostumeMonster;
        s_art.TryGetMonster(costume, out CompiledVectorRig? rig).Should().BeTrue();
        RemoteEntityView monster = new(1UL, EntityKind.Monster, "Slime", new Vector2(100f, 200f), Vector2.Zero, 8f, 10f, 10f, costume, Rank: rank);

        using GeometryBatch batch = this.Begun();
        new FestivalHatPainter(new LoadedArt(s_art, new LootDropTracker())).DrawCostume(batch, this._session, in monster);

        float middle = 200f + 8f - (rig!.WorldHeight * 0.5f);
        VertexHeights(batch).Should().NotBeEmpty().And.OnlyContain(y => y < middle);
    }

    [Theory]
    [InlineData(SeasonKind.Christmas)]
    [InlineData(SeasonKind.Halloween)]
    [InlineData(SeasonKind.Tet)]
    [InlineData(SeasonKind.HungKings)]
    [InlineData(SeasonKind.MidAutumn)]
    public void FestivalHat_IsCountedInTheHeightOfWhoWearsIt(SeasonKind season)
    {
        using SeasonStatus status = new() { Season = season };
        ((SeasonSession)this.SessionField("_season")).OnStatus(status);
        ushort costume = this._session.Season.Festivals.Get(season)!.CostumeMonster;
        RemoteEntityView monster = new(
            1UL, EntityKind.Monster, "Slime", new Vector2(100f, 200f), Vector2.Zero, 8f, 10f, 10f, costume, SpawnAgeSeconds: 10f);

        using GeometryBatch batch = this.Begun();
        new FestivalHatPainter(new LoadedArt(s_art, new LootDropTracker())).DrawCostume(batch, this._session, in monster);

        float top = FigureCrown.FootY(in monster) - FigureCrown.Height(in monster, s_art, this._session);
        VertexHeights(batch).Should().NotBeEmpty().And.OnlyContain(y => y >= top - 1f, "no part of the hat is over its wearer");
    }

    [Theory]
    [InlineData(EntityKind.Monster, MonsterRank.Mythic, 1, 1.24f)]
    [InlineData(EntityKind.Monster, MonsterRank.Normal, 1, 1f)]
    [InlineData(EntityKind.Pet, MonsterRank.Normal, 1, 0.65f)]
    [InlineData(EntityKind.Pet, MonsterRank.Normal, 20, 0.95f)]
    public void NamePlate_HangsAboveTheDrawnHeight(EntityKind kind, MonsterRank rank, int level, float scale)
    {
        s_art.TryGetMonster(Slime, out CompiledVectorRig? rig).Should().BeTrue();
        RemoteEntityView actor = new(1UL, kind, "Slime", new Vector2(100f, 200f), Vector2.Zero, 8f, 10f, 10f, Slime, Level: (ushort)level, Rank: rank);

        Vector2 crown = FigureCrown.Over(in actor, s_art, this._session);

        crown.Y.Should().BeApproximately(208f - (rig!.WorldHeight * scale) - 4f, 0.01f);
    }

    [Fact]
    public void NamePlate_OfAMountedPlayer_IsRaisedByTheSaddle_UntilTheyFall()
    {
        this._session.Feature<GameConfigSession>().Apply(ShippedConfig.Catalog("items"));
        ChunkWorld2D map = new(new ProceduralWorldGenerator(42UL), Tile);
        map.LayTile(10, 10, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
        ReplicatedWorld world = this._session.ReplicatedWorld;
        world.ChunkWorld = map;
        world.Kind = WorldKind.Overworld;
        Vector2 at = new(10.5f * Tile, 10.5f * Tile);
        RemoteEntityView walker = new(1UL, EntityKind.Player, "Rider", at, Vector2.Zero, 7f, 100f, 100f);
        RemoteEntityView rider = walker with { EquippedWeaponId = 442 };
        RemoteEntityView fallen = rider with { CurrentHealth = 0f };

        float onFoot = FigureCrown.Over(in walker, s_art, this._session).Y;
        s_art.TryGetRide(442U, out CompiledRideArt? stag).Should().BeTrue();

        FigureCrown.Over(in rider, s_art, this._session).Y
            .Should().BeApproximately(onFoot - RiderSeat.Lift(stag!), 0.01f);
        FigureCrown.Over(in fallen, s_art, this._session).Y
            .Should().BeApproximately(onFoot, 0.01f);
    }

    [Fact]
    public void Footing_OfAMountedPlayer_CastsItsShadowsWithTheAnimalsSize()
    {
        this._session.Feature<GameConfigSession>().Apply(ShippedConfig.Catalog("items"));
        ChunkWorld2D map = new(new ProceduralWorldGenerator(42UL), Tile);
        map.LayTile(10, 10, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
        ReplicatedWorld world = this._session.ReplicatedWorld;
        world.ChunkWorld = map;
        world.Kind = WorldKind.Overworld;
        Vector2 at = new(10.5f * Tile, 10.5f * Tile);
        RemoteEntityView rider = new(1UL, EntityKind.Player, "Rider", at, Vector2.Zero, 7f, 100f, 100f) { EquippedWeaponId = 441 };
        s_art.TryGetRide(441U, out CompiledRideArt? wolf).Should().BeTrue();

        ActorFooting footing = ActorFooting.Remote(this._session, in rider, s_art);

        footing.IsGrounded.Should().BeTrue("a rider has the contact and sun shadow of any figure");
        footing.Radius.Should().Be(wolf!.ShadowRadius);
        footing.BodyRadius.Should().Be(7f, "status effects wrap the figure, not the animal");
        footing.Height.Should().Be(wolf.Behind.WorldHeight);
    }

    [Fact]
    public void RiderWhoWadesIn_StartsNoChange_AndIsNotDrawnInTheSaddle()
    {
        this._session.Feature<GameConfigSession>().Apply(ShippedConfig.Catalog("items"));
        ChunkWorld2D map = new(new ProceduralWorldGenerator(42UL), Tile);
        for (int x = 7; x <= 14; x++)
        {
            for (int y = 8; y <= 12; y++)
            {
                bool wet = x >= 11;
                map.LayTile(x, y, new MapTile(wet ? BiomeKind.ShallowWater : BiomeKind.LushPlains, wet ? WaterDepth.ToElevation(0.02f) : 0.5f, 0.5f, 0.5f, false, 0));
            }
        }

        ReplicatedWorld world = this._session.ReplicatedWorld;
        world.ChunkWorld = map;
        world.Kind = WorldKind.Overworld;
        MountChoreography mounts = new(s_art, new ActorAnimationTracker());
        float time = 10f;
        bool waded = false;
        for (float x = 9.5f * Tile; x < 13f * Tile; x += 4f)
        {
            RemoteEntityView rider = new(1UL, EntityKind.Player, "Rider", new Vector2(x, 10.5f * Tile), new Vector2(120f, 0f), 7f, 100f, 100f) { EquippedWeaponId = 440 };
            ActorFooting footing = ActorFooting.Remote(this._session, in rider, s_art);
            RiderMoment moment = new(1UL, footing.Mount, footing.Foot, Direction8.East, rider.Velocity, false, default, footing.CanGetOnOrOff);

            MountScene scene = mounts.Prepare(in moment, ImpactFeelOptions.Default, detailed: true, time += 1f / 30f);

            if (footing.Mount is null)
            {
                waded = true;
                scene.Mount.Should().BeNull("nobody gets off in the water, at {0}", x);
                scene.RiderClip.Should().BeNull();
            }
        }

        waded.Should().BeTrue("the walk crosses the shore");
        mounts.Changes.Count.Should().Be(0);
    }

    [Fact]
    public void Petals_DriftByTheWindOfTheFrame_WhenTheWindChanges()
    {
        const float Frame = 1f / 60f;
        float drift = 0f;
        for (int i = 0; i < 6000; i++)
        {
            drift = PetalDrift.Advance(drift, 0.6f, Frame);
        }

        float next = PetalDrift.Advance(drift, 1.4f, Frame);

        ((next - drift + PetalDrift.Cell) % PetalDrift.Cell).Should().BeApproximately(16f * 1.4f * Frame, 0.001f);
    }

    [Fact]
    public void DyingMonster_IsDrawnAtItsDepth_BehindWhoeverStandsInFront()
    {
        this.Spawn(1UL, y: 160f, health: 10f);
        this.Spawn(2UL, y: 100f, health: 0f);
        this.Spawn(3UL, y: 40f, health: 10f);
        using EntityDespawn killed = new() { NetworkId = 2UL };
        this._session.Feature<RemoteEntitySession>().OnEntityDespawn(killed);
        Stage stage = this.Collected();

        stage.Depths().Should().Equal(("RemoteEntity", 48f), ("DyingMonster", 108f), ("RemoteEntity", 168f));
    }

    [Fact]
    public void DyingMonster_IsDrawnByTheSortedPass()
    {
        this.Spawn(2UL, y: 100f, health: 0f);
        using EntityDespawn killed = new() { NetworkId = 2UL };
        this._session.Feature<RemoteEntitySession>().OnEntityDespawn(killed);
        using GeometryBatch batch = this.Begun();
        Stage stage = this.Collected();

        stage.Draw(batch);

        VertexHeights(batch).Should().NotBeEmpty();
    }

    // The collectors and the standing pass as the renderer wires them, without the frame around them.
    private Stage Collected()
    {
        Stage stage = new();
        stage.Collect(this._session);
        return stage;
    }

    private static List<float> VertexHeights(GeometryBatch batch)
    {
        List<float> heights = new(BatchContents.VertexCount(batch));
        foreach (VertexColor vertex in BatchContents.Vertices(batch))
        {
            heights.Add(vertex.Position.Y);
        }

        return heights;
    }

    // The renderer makes its batch on the first frame; a test draws one pass without the frame around it.
    private GeometryBatch Begun()
    {
        GeometryBatch batch = new(this._device);
        batch.Begin();
        return batch;
    }

    private void Spawn(ulong id, float y, float health)
    {
        this._session.ReplicatedWorld.Simulation ??= new WorldSimulation(tickRate: 30);
        this._session.ReplicatedWorld.ChunkWorld ??= new ChunkWorld2D(new ProceduralWorldGenerator(1337UL));
        using EntitySpawn spawn = new()
        {
            NetworkId = id,
            Kind = EntityKind.Monster,
            ArchetypeId = Slime,
            Name = "Slime",
            PositionX = 100f,
            PositionY = y,
            Radius = 8f,
            CurrentHealth = health,
            MaxHealth = 10f,
        };
        this._session.Feature<RemoteEntitySession>().OnEntitySpawn(spawn);
    }

    private object SessionField(string name) => typeof(MultiplayerSession).GetField(name, Private)!.GetValue(this._session)!;

    private sealed class Stage
    {
        private readonly LootDropTracker _loot = new();
        private readonly LoadedArt _art;
        private readonly ImpactPresenter _impact = new();
        private readonly GrassBend _grass = new();
        private readonly FiguresInView _figures;
        private readonly DepthOrder _order = new();
        private WorldFrame _frame;

        public Stage()
        {
            _art = new LoadedArt(s_art, _loot);
            _figures = new FiguresInView(_art, _loot, _impact, _grass);
        }

        public void Collect(IWorldReadModel world)
        {
            _frame = new WorldFrame
            {
                World = world,
                Chunks = world.TryGetChunkWorld()!,
                View = new ViewBounds(-1000f, -1000f, 1000f, 1000f),
                Feel = ImpactFeelOptions.Default,
                Quality = GraphicsQuality.Low,
            };
            _figures.Collect(in _frame);
            _order.Gather(null, _figures);
        }

        // Sorted as the standing pass sorts them.
        public List<(string, float)> Depths()
        {
            List<(string Kind, float SortY)> depths = [];
            foreach (DepthKey key in _order.Sorted())
            {
                depths.Add((key.Kind.ToString(), key.SortY));
            }

            return depths;
        }

        public void Draw(GeometryBatch batch)
        {
            HeroSight sight = new();
            PropImpactPresenter impacts = new(new CombatFeedbackTracker(), _impact, _art.Library, _loot);
            PropsPainter props = new(_art, new PropsInView(_art, impacts), impacts, _grass, sight, new WeatherMarks());
            FiguresPainter figures = new(_art, _figures, _impact, new FestivalHatPainter(_art));
            new StandingPass(props, figures, new HousesPass(new BoundWorld(), _art), sight, _art, _grass).Draw(in _frame, batch, [], _order);
        }
    }
}
