// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Maps.Environment.S2C;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Composition.Passes;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.Rendering.World.Actors.Mounts;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Desktop.Rendering.World.Sky.Motes;
using Carbon.Desktop.Rendering.World.Structures.Lighting;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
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
    private const ushort Slime = 101;
    private const float Tile = 32f;

    private static readonly ColorRgba s_hatRed = new(214, 40, 57, 255);
    private static readonly ColorRgba s_hatWhite = new(248, 250, 252, 255);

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
        using SeasonChangedEvent christmas = new() { Season = SeasonKind.Christmas };
        this._session.Parts.Services.Season.OnStatus(christmas);
        ushort costume = this._session.Season.Festivals.Get(SeasonKind.Christmas)!.CostumeMonster;
        s_art.TryGetMonster(costume, out CompiledVectorRig? rig).Should().BeTrue();
        RemoteEntityView monster = new(1UL, EntityKind.Monster, "Slime", new Vector2(100f, 200f), Vector2.Zero, 8f, 10f, 10f, costume, Rank: rank);

        using GeometryBatch batch = this.HatOn(in monster);

        float middle = 200f + 8f - (rig!.WorldHeight * 0.5f);
        VertexHeights(batch).Should().NotBeEmpty().And.OnlyContain(y => y < middle);
    }

    [Fact]
    public void FestivalHat_WhileASlimeHops_StaysOnTheTopOfTheDrawnBody()
    {
        using SeasonChangedEvent christmas = new() { Season = SeasonKind.Christmas };
        this._session.Parts.Services.Season.OnStatus(christmas);
        this._session.ReplicatedWorld.Simulation = new WorldSimulation(tickRate: 30);
        this._session.ReplicatedWorld.ChunkWorld = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL));
        ushort costume = this._session.Season.Festivals.Get(SeasonKind.Christmas)!.CostumeMonster;
        RemoteEntityView slime = new(
            1UL, EntityKind.Monster, "Slime", new Vector2(100f, 200f), new Vector2(40f, 0f), 8f, 10f, 10f, costume, SpawnAgeSeconds: 10f);
        Stage stage = this.Collected();

        List<float> gaps = [];
        for (int i = 0; i < 40; i++)
        {
            using GeometryBatch batch = this.Begun();
            stage.DrawOther(batch, in slime, time: 1f + (i / 30f));
            gaps.Add(BrimUnderTheTop(batch));
        }

        (gaps.Max() - gaps.Min()).Should().BeLessThan(2.5f, "the hat rises and sinks with the body under it");
    }

    [Theory]
    [InlineData(SeasonKind.Christmas)]
    [InlineData(SeasonKind.Halloween)]
    [InlineData(SeasonKind.Tet)]
    [InlineData(SeasonKind.HungKings)]
    [InlineData(SeasonKind.MidAutumn)]
    public void FestivalHat_IsCountedInTheHeightOfWhoWearsIt(SeasonKind season)
    {
        using SeasonChangedEvent status = new() { Season = season };
        this._session.Parts.Services.Season.OnStatus(status);
        ushort costume = this._session.Season.Festivals.Get(season)!.CostumeMonster;
        RemoteEntityView monster = new(
            1UL, EntityKind.Monster, "Slime", new Vector2(100f, 200f), Vector2.Zero, 8f, 10f, 10f, costume, SpawnAgeSeconds: 10f);

        using GeometryBatch batch = this.HatOn(in monster);

        float top = FigureCrown.FootY(in monster) - FigureCrown.Height(in monster, s_art, this._session.Figures());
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

        Vector2 crown = FigureCrown.Over(in actor, s_art, this._session.Figures());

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

        float onFoot = FigureCrown.Over(in walker, s_art, this._session.Figures()).Y;
        s_art.TryGetRide(442U, out CompiledRideArt? stag).Should().BeTrue();

        FigureCrown.Over(in rider, s_art, this._session.Figures()).Y
            .Should().BeApproximately(onFoot - RiderSeat.Lift(stag!), 0.01f);
        FigureCrown.Over(in fallen, s_art, this._session.Figures()).Y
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

        ActorFooting footing = ActorFooting.Remote(this._session.Figures(), in rider, s_art);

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
        MountChoreography mounts = new(s_art, new FigureAnimator());
        float time = 10f;
        bool waded = false;
        for (float x = 9.5f * Tile; x < 13f * Tile; x += 4f)
        {
            RemoteEntityView rider = new(1UL, EntityKind.Player, "Rider", new Vector2(x, 10.5f * Tile), new Vector2(120f, 0f), 7f, 100f, 100f) { EquippedWeaponId = 440 };
            ActorFooting footing = ActorFooting.Remote(this._session.Figures(), in rider, s_art);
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
        using EntityLeftViewEvent killed = new() { NetworkId = 2UL };
        this._session.Feature<RemoteEntitySession>().OnEntityLeftViewEvent(killed);
        Stage stage = this.Collected();

        stage.Depths().Should().Equal(("RemoteEntity", 48f), ("DyingMonster", 108f), ("RemoteEntity", 168f));
    }

    [Fact]
    public void DyingMonster_IsDrawnByTheSortedPass()
    {
        this.Spawn(2UL, y: 100f, health: 0f);
        using EntityLeftViewEvent killed = new() { NetworkId = 2UL };
        this._session.Feature<RemoteEntitySession>().OnEntityLeftViewEvent(killed);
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

    // The hat alone, on the head of a monster drawn first.
    private GeometryBatch HatOn(in RemoteEntityView monster)
    {
        this._session.ReplicatedWorld.Simulation = new WorldSimulation(tickRate: 30);
        this._session.ReplicatedWorld.ChunkWorld = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL));
        LoadedArt art = new(s_art, new LootDropTracker());
        using GeometryBatch figure = this.Begun();
        art.Actors.DrawRemoteEntity(
            figure, this._session.Figures(), this._session, in monster, new ImpactPresenter(), [], new DrawMoment(ImpactFeelOptions.Default, 0f));
        GeometryBatch hat = this.Begun();
        new FestivalHatPainter(art).DrawCostume(hat, this._session.Season, in monster, art.Actors.RemoteHeadSeat);
        return hat;
    }

    // How far the brim of the Christmas hat lies under the highest point of the body that wears it.
    private static float BrimUnderTheTop(GeometryBatch batch)
    {
        float top = float.MaxValue;
        float brim = float.MinValue;
        foreach (VertexColor vertex in BatchContents.Vertices(batch))
        {
            if (vertex.Color == s_hatRed.PackedValue)
            {
                brim = MathF.Max(brim, vertex.Position.Y);
            }
            else if (vertex.Color != s_hatWhite.PackedValue)
            {
                top = MathF.Min(top, vertex.Position.Y);
            }
        }

        brim.Should().BeGreaterThan(float.MinValue, "the hat is drawn");
        return brim - top;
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
        using EntityEnteredViewEvent spawn = new()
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
        this._session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(spawn);
    }

    private sealed class Stage
    {
        private readonly LootDropTracker _loot = new();
        private readonly LoadedArt _art;
        private readonly ImpactPresenter _impact = new();
        private readonly GrassBend _grass = new();
        private readonly FiguresInView _figures;
        private readonly DepthOrder _order = new();
        private WorldFrame _frame;
        private IWorldReadModel? _world;

        public Stage()
        {
            _art = new LoadedArt(s_art, _loot);
            _figures = new FiguresInView(_art, _loot, _impact, _grass);
        }

        public void Collect(IWorldReadModel world)
        {
            _world = world;
            _frame = new WorldFrame
            {
                Chunks = world.TryGetChunkWorld()!,
                View = new ViewBounds(-1000f, -1000f, 1000f, 1000f),
                Feel = ImpactFeelOptions.Default,
                Quality = GraphicsQuality.Low,
            };
            _figures.Collect(in _frame, world.Figures(), world.Own(), world);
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

        /// <summary>One moving figure and what it wears, as the standing pass draws it at <paramref name="time"/>.</summary>
        public void DrawOther(GeometryBatch batch, in RemoteEntityView remote, float time)
        {
            _figures.Remotes.Clear();
            _figures.Remotes.Add(remote);
            WorldFrame frame = new() { Chunks = _frame.Chunks, View = _frame.View, Feel = _frame.Feel, Quality = _frame.Quality, Time = time };
            this.Painter().DrawOther(in frame, batch, [], 0);
        }

        public void Draw(GeometryBatch batch)
        {
            HeroSight sight = new();
            PropImpactPresenter impacts = new(new CombatFeedbackTracker(), _impact, _art.Library, _loot);
            PropsPainter props = new(_art, new PropsInView(_art, impacts), impacts, _grass, sight, new WeatherMarks());
            StandingPass standing = new(props, this.Painter(), new HousesPass(new BoundWorld(), _art), new LighthouseRenderer(sight), sight, _grass);
            standing.Draw(in _frame, batch, [], _order, HeroOutline.LocalBox(_world!.Figures(), _world!.Own(), _art.Library));
        }

        private FiguresPainter Painter()
        {
            FiguresPainter painter = new(_art, _figures, _impact, new FestivalHatPainter(_art));
            painter.Bind(_world!.Figures(), _world!.Own(), _world!.Travel);
            return painter;
        }
    }
}
