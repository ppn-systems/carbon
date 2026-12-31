// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Water;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compilation.Rigs;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>ADR-032 D13: the light a diver carries and the lights of the creatures of the deep.</summary>
public sealed class DeepLightTests
{
    private static readonly ChunkWorld2D s_ground = FlatGround.Water(reach: 32);

    private const float Tile = 32f;
    private const ushort DriftJelly = 112;
    private const ushort AbyssEel = 113;
    private const ushort Leviathan = 114;

    private static readonly RectangleF s_view = new(-2000f, -2000f, 4000f, 4000f);
    private static readonly VectorArtLibrary s_art =
        VectorArtLibrary.LoadOrDefault() ?? throw new InvalidOperationException("resources/art must be available");

    [Fact]
    public void Collect_Diving_FadesTheDiversOwnLightInOver400Ms()
    {
        DiverLights divers = new();
        List<PointLight> lights = [];
        IWorldReadModel world = Sea();

        divers.Collect(lights, Water(SwimState.Diving), default, world.Figures(), in s_view, 0.2f, lit: true);
        divers.Collect(lights, Water(SwimState.Diving), default, world.Figures(), in s_view, 0.2f, lit: true);
        divers.Collect(lights, Water(SwimState.Diving), default, world.Figures(), in s_view, 1f, lit: true);

        lights.Should().HaveCount(3);
        lights[0].Intensity.Should().BeApproximately(0.275f, 0.001f);
        lights[1].Intensity.Should().BeApproximately(0.55f, 0.001f);
        lights[2].Intensity.Should().BeApproximately(0.55f, 0.001f);
        lights.Should().OnlyContain(l => l.Radius == 180f && l.Color == new ColorRgba(191, 239, 255));
    }

    [Fact]
    public void Collect_OnTheSurface_GivesNoLightAndStartsTheFadeAgain()
    {
        DiverLights divers = new();
        List<PointLight> lights = [];
        IWorldReadModel world = Sea();
        divers.Collect(lights, Water(SwimState.Diving), default, world.Figures(), in s_view, 1f, lit: true);
        lights.Clear();

        divers.Collect(lights, Water(SwimState.Swimming), default, world.Figures(), in s_view, 1f, lit: true);
        divers.Collect(lights, Water(SwimState.Diving), default, world.Figures(), in s_view, 0.1f, lit: true);

        lights.Should().ContainSingle().Which.Intensity.Should().BeApproximately(0.1375f, 0.001f);
    }

    [Fact]
    public void Collect_ManyDiversInView_LightsAtMostEightOfThemAndNobodyDryOrDead()
    {
        List<RemoteEntityView> others =
        [
            Player(1, new Vector2(2.5f * Tile, 8f * Tile)), // on land
            Player(2, new Vector2(10f * Tile, 8f * Tile), health: 0f),
        ];
        others.AddRange(Enumerable.Range(3, 12).Select(i => Player((ulong)i, new Vector2(10f * Tile, 8f * Tile))));
        List<PointLight> lights = [];

        new DiverLights().Collect(lights, Water(SwimState.Diving), default, Sea([.. others]).Figures(), in s_view, 1f, lit: true);

        lights.Should().HaveCount(1 + DiverLights.MaxOthers);
        lights.Skip(1).Should().OnlyContain(l => l.Intensity == 0.35f && l.Position.X == 10f * Tile);
    }

    [Theory]
    [InlineData(DriftJelly, 1, 70f)]
    [InlineData(AbyssEel, 3, 34f)]
    [InlineData(Leviathan, 3, 260f)]
    public void Collect_CreatureOfTheDeep_CarriesTheLightsOfItsArtFile(ushort archetype, int count, float widest)
    {
        List<PointLight> lights = [];

        CreatureLights.Collect(lights, s_art, [Monster(1, archetype, default)], in s_view, 0f, steady: true, afterDark: false, s_ground);

        lights.Should().HaveCount(count);
        lights.Max(l => l.Radius).Should().Be(widest);
    }

    [Fact]
    public void Collect_CreatureFacingWest_MirrorsItsLights()
    {
        List<PointLight> east = [];
        List<PointLight> west = [];

        CreatureLights.Collect(east, s_art, [Monster(1, Leviathan, new Vector2(1f, 0f))], in s_view, 0f, steady: true, afterDark: false, s_ground);
        CreatureLights.Collect(west, s_art, [Monster(1, Leviathan, new Vector2(-1f, 0f))], in s_view, 0f, steady: true, afterDark: false, s_ground);

        east[0].Position.X.Should().BeGreaterThan(0f);
        west[0].Position.Should().Be(new Vector2(-east[0].Position.X, east[0].Position.Y));
    }

    [Fact]
    public void Collect_LeviathanWindingUp_GlowsTwiceAsBright()
    {
        List<PointLight> calm = [];
        List<PointLight> winding = [];
        AttackPhaseView windup = new(default, AttackPhase.Windup, 0.5f, default, default, 0f, 0f, default);

        CreatureLights.Collect(calm, s_art, [Monster(1, Leviathan, default)], in s_view, 0f, steady: true, afterDark: false, s_ground);
        CreatureLights.Collect(winding, s_art, [Monster(1, Leviathan, default) with { Attack = windup }], in s_view, 0f, steady: true, afterDark: false, s_ground);

        winding.Select(l => l.Intensity).Should().Equal(calm.Select(l => l.Intensity * 2f));
    }

    [Fact]
    public void Collect_BossOfTheAbyss_HasARimOfLightBehindItsUpperLeft()
    {
        RemoteEntityView boss = Monster(1, Leviathan, default) with { Rank = MonsterRank.Boss };
        List<PointLight> shallow = [];
        List<PointLight> deep = [];

        CreatureLights.Collect(shallow, s_art, [boss], in s_view, 0f, steady: true, afterDark: false, FlatGround.Water(reach: 8));
        CreatureLights.Collect(deep, s_art, [boss], in s_view, 0f, steady: true, afterDark: false, FlatGround.Water(1f, reach: 8));

        deep.Should().HaveCount(shallow.Count + 1);
        PointLight rim = deep[0];
        rim.Intensity.Should().Be(0.35f);
        rim.Position.X.Should().BeLessThan(boss.Position.X);
        rim.Position.Y.Should().BeLessThan(boss.Position.Y);
    }

    [Fact]
    public void Collect_Breathing_SwellsAndFadesUnlessHeldSteady()
    {
        List<PointLight> first = [];
        List<PointLight> later = [];
        List<PointLight> still = [];
        RemoteEntityView[] jelly = [Monster(1, DriftJelly, default)];

        CreatureLights.Collect(first, s_art, jelly, in s_view, 0f, steady: false, afterDark: false, s_ground);
        CreatureLights.Collect(later, s_art, jelly, in s_view, 1.2f, steady: false, afterDark: false, s_ground);
        CreatureLights.Collect(still, s_art, jelly, in s_view, 1.2f, steady: true, afterDark: false, s_ground);

        later[0].Intensity.Should().NotBeApproximately(first[0].Intensity, 0.01f, "half a breath later the glow has turned");
        still[0].Intensity.Should().Be(0.7f);
    }

    [Fact]
    public void Collect_MoreCreaturesThanTheLimit_AddsNoMoreThanTheAllowedLights()
    {
        RemoteEntityView[] swarm = [.. Enumerable.Range(1, 40).Select(i => Monster((ulong)i, AbyssEel, default))];
        List<PointLight> lights = [];

        CreatureLights.Collect(lights, s_art, swarm, in s_view, 0f, steady: true, afterDark: false, s_ground);

        lights.Should().HaveCount(CreatureLights.MaxLights);
    }

    [Fact]
    public void Collect_OutOfViewOrWithoutLights_AddsNothing()
    {
        RectangleF elsewhere = new(5000f, 5000f, 100f, 100f);
        List<PointLight> lights = [];

        CreatureLights.Collect(lights, s_art, [Monster(1, Leviathan, default)], in elsewhere, 0f, steady: true, afterDark: false, s_ground);
        CreatureLights.Collect(lights, s_art, [Player(2, default)], in s_view, 0f, steady: true, afterDark: false, s_ground);

        lights.Should().BeEmpty();
    }

    [Theory]
    [InlineData("\"radius\": 0, \"intensity\": 0.5")]
    [InlineData("\"radius\": 10, \"intensity\": 1.5")]
    [InlineData("\"radius\": 10, \"intensity\": 0.5, \"windupScale\": 0.5")]
    [InlineData("\"radius\": 10, \"intensity\": 0.5, \"breathSeconds\": -1")]
    public void CompileRig_ALightOutsideItsRange_IsRefused(string fields)
    {
        string source = Path.Combine(RepoRoot(), "resources", "art", "monsters", "drift_jelly.cvg.json");
        string text = File.ReadAllText(source);
        int lights = text.IndexOf("\"lights\"", StringComparison.Ordinal);
        int end = text.IndexOf(']', lights);
        string broken = string.Concat(text.AsSpan(0, lights), "\"lights\": [ { " + fields + " } ]", text.AsSpan(end + 1));
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, broken);

            Action compile = () => RigCompiler.Compile(file, "Jelly", 1, "#FFFFFF");

            compile.Should().Throw<InvalidDataException>().WithMessage("*light 0*");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void Collect_WhileTooBrightForLamps_StillRunsTheFadeButAddsNothing()
    {
        DiverLights divers = new();
        List<PointLight> lights = [];
        IWorldReadModel world = Sea();
        divers.Collect(lights, Water(SwimState.Diving), default, world.Figures(), in s_view, 1f, lit: true);
        lights.Clear();

        divers.Collect(lights, Water(SwimState.Swimming), default, world.Figures(), in s_view, 1f, lit: false);
        divers.Collect(lights, Water(SwimState.Diving), default, world.Figures(), in s_view, 0.1f, lit: false);
        lights.Should().BeEmpty();
        divers.Collect(lights, Water(SwimState.Diving), default, world.Figures(), in s_view, 0.1f, lit: true);

        lights.Should().ContainSingle().Which.Intensity.Should().BeApproximately(0.275f, 0.001f, "surfacing restarted the fade, and it ran on unseen");
    }

    [Fact]
    public void Collect_SailorOverDeepWater_CarriesNoDiversLight()
    {
        SyncedItemCatalog items = new();
        ushort boat = (ushort)items.Rules.ItemCatalog.ResolveId("wood_boat");
        Vector2 sea = new(10f * Tile, 8f * Tile);
        IWorldReadModel world = Sea(Player(1, sea) with { EquippedWeaponId = boat }, Player(2, sea));
        world.Items.Returns(items);
        List<PointLight> lights = [];

        new DiverLights().Collect(lights, Water(SwimState.Swimming), default, world.Figures(), in s_view, 1f, lit: true);

        lights.Should().ContainSingle("only the swimmer without a boat dives");
    }

    [Theory]
    [InlineData(-1f, 0f, 0f, 0f, true)] // facing west
    [InlineData(-1f, 0f, 0f, -1f, false)] // facing west, striking straight up: the body is drawn facing north
    [InlineData(0f, 0f, 0f, 0f, false)] // no facing and at rest
    public void Collect_Creature_MirrorsItsLightsAsItsBodyIsDrawn(float facingX, float facingY, float aimX, float aimY, bool mirrored)
    {
        RemoteEntityView creature = Monster(1, Leviathan, new Vector2(facingX, facingY));
        if (aimX != 0f || aimY != 0f)
        {
            creature = creature with { Attack = new AttackPhaseView(AttackKind.Melee, AttackPhase.Windup, 0.5f, default, new Vector2(aimX, aimY), 40f, 0f, default) };
        }

        AssertMirrored(creature, mirrored);
    }

    [Fact]
    public void Collect_CreatureWithNoFacingMovingWest_MirrorsItsLights() =>
        AssertMirrored(Monster(1, Leviathan, default) with { Velocity = new Vector2(-30f, 0f) }, mirrored: true);

    [Fact]
    public void Draw_DivingAtTheBorderOfTheDeep_FadesThePaintOutOverOneTileToEachSide()
    {
        using GeometryCapture capture = new();
        ChunkWorld2D world = CreateSea(shallow: 0.05f);
        RectangleF view = new(3f * Tile, 8f * Tile, 10f * Tile, Tile / 2f);

        IReadOnlyList<VertexColor> drawn = capture.Draw(batch => WaterBody.Draw(batch, Water(SwimState.Diving), 0f, nightVision: false, world, in view));

        // Deep from x = 9: half the tiles around that line of corners are deep.
        drawn.Min(v => v.Position.X).Should().Be(8f * Tile, "no more than one tile of the shallows is touched");
        Opacities(drawn, 8f * Tile).Should().Equal(0);
        Opacities(drawn, 9f * Tile).Should().Equal(100);
        Opacities(drawn, 10f * Tile).Should().Equal(200);
    }

    [Fact]
    public void Draw_DivingInOpenDeepWater_PaintsOneRectangleARow()
    {
        using GeometryCapture capture = new();
        ChunkWorld2D world = CreateSea(shallow: 0.05f);
        RectangleF view = new(11f * Tile, 8f * Tile, 2.5f * Tile, Tile / 2f);

        IReadOnlyList<VertexColor> drawn = capture.Draw(batch => WaterBody.Draw(batch, Water(SwimState.Diving), 0f, nightVision: false, world, in view));

        drawn.Should().HaveCount(capture.Draw(batch => batch.FillRectangle(view, default)).Count);
        drawn.Should().OnlyContain(v => (v.Color >> 24) == 200);
    }

    [Fact]
    public void QuadOf_CorelessLight_IsTheWideRingOnly()
    {
        PointLight lamp = new(default, 180f, new ColorRgba(191, 239, 255), 1f);

        (byte whole, bool wholeRing) = LampQuads.QuadOf(in lamp, strength: 1f, share: 0.45f);
        (byte ring, bool ringOnly) = LampQuads.QuadOf(lamp with { Coreless = true }, strength: 1f, share: 0.45f);

        wholeRing.Should().BeFalse();
        ringOnly.Should().BeTrue("a coreless light is drawn without its bright middle");
        ring.Should().BeLessThan(whole);
        ring.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Collect_OnLowQuality_TheOwnLightHasNoBrightMiddle()
    {
        List<PointLight> lights = [];
        IWorldReadModel world = Sea(Player(1, new Vector2(10f * Tile, 8f * Tile)));

        new DiverLights().Collect(lights, Water(SwimState.Diving), default, world.Figures(), in s_view, 1f, lit: true, coreless: true);

        lights.Select(l => l.Coreless).Should().Equal(true, false);
    }

    [Fact]
    public void ColorFor_NightVisionAtNoon_IsTheNightsBlue()
    {
        WaterView water = Water(SwimState.Diving);

        WaterBody.ColorFor(in water, 0f, nightVision: true).Should().Be(WaterBody.ColorFor(in water, 1f, nightVision: false));
        WaterBody.ColorFor(in water, 0f, nightVision: true).Should().NotBe(WaterBody.ColorFor(in water, 0f, nightVision: false));
    }

    private static IEnumerable<int> Opacities(IReadOnlyList<VertexColor> drawn, float x) =>
        drawn.Where(v => v.Position.X == x).Select(v => (int)(v.Color >> 24)).Distinct();

    private static void AssertMirrored(RemoteEntityView creature, bool mirrored)
    {
        List<PointLight> drawn = [];
        List<PointLight> east = [];
        CreatureLights.Collect(drawn, s_art, [creature], in s_view, 0f, steady: true, afterDark: false, s_ground);
        CreatureLights.Collect(east, s_art, [Monster(1, Leviathan, new Vector2(1f, 0f))], in s_view, 0f, steady: true, afterDark: false, s_ground);

        drawn.Select(l => l.Position.X).Should().Equal(east.Select(l => mirrored ? -l.Position.X : l.Position.X));
    }

    private static IWorldReadModel Sea(params RemoteEntityView[] others)
    {
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.ChunkWorld.Returns(CreateSea());
        world.RemoteEntities.Returns(others);
        world.Items.Returns(new SyncedItemCatalog());
        return world;
    }

    private static WaterView Water(SwimState state) => new(state, WaterDepthTier.Deep, 0.15f, 20f, 30f);

    private static RemoteEntityView Player(ulong id, Vector2 position, float health = 100f) =>
        new(id, EntityKind.Player, "diver", position, default, 7f, health, 100f);

    private static RemoteEntityView Monster(ulong id, ushort archetype, Vector2 facing) =>
        new(id, EntityKind.Monster, "creature", default, default, 9f, 100f, 100f, archetype, facing);

    private static string RepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Carbon.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    // Land to x = 5, deep water from x = 9.
    private static ChunkWorld2D CreateSea(float shallow = 0.15f)
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(99UL), tileSize: Tile);
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 3);
        Chunk2D chunk = world.Chunks.GetOrCreate(0, 0);
        _ = chunk.Props.RemoveAll(static _ => true);
        for (int y = 2; y <= 14; y++)
        {
            for (int x = 2; x <= 15; x++)
            {
                float depth = x <= 5 ? 0f : x <= 8 ? shallow : 0.15f;
                BiomeKind biome = depth > 0f ? WaterDepth.BiomeFor(WaterDepth.TierOf(depth)) : BiomeKind.LushPlains;
                float elevation = depth > 0f ? WaterDepth.ToElevation(depth) : 0.5f;
                chunk.SetTile(x, y, new MapTile(biome, elevation, 0.5f, 0.5f, BiomeProperties.Get(biome).IsSolid, Variant: 0));
            }
        }

        return world;
    }
}
