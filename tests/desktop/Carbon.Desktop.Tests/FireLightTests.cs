// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Environment;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Menu.Backdrop.Camp;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Composition;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.PostProcessing;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.Rendering.World.Structures.Lighting;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Firelight is warm at every hour, costs one quad and comes from one table; stall lamps hang where a trader stands.</summary>
public sealed class FireLightTests
{
    private const float TileSize = 32f;
    private const float LightMapShare = LampQuads.LampShare;
    private const float LowShare = 0.45f;

    // The grey stone the hub and the villages are paved with.
    private static readonly Vector3 s_paving = new(0.55f, 0.57f, 0.60f);

    [Theory]
    [InlineData(19.7f, MoonPhase.FullMoon, 25f)]
    [InlineData(23f, MoonPhase.FullMoon, 32f)]
    [InlineData(23f, MoonPhase.NewMoon, 32f)]
    public void Composite_PavingBesideACampfire_IsWarmAtDuskAndNight(float hour, MoonPhase moon, float lowest)
    {
        WorldSky atmosphere = At(hour, moon);
        StationLights.TryGet(StructureKind.Campfire, out StationLight fire).Should().BeTrue();
        float k = fire.Intensity * MathF.Pow(atmosphere.Scene.Gloom, 1.1f);
        Vector3 colour = new(fire.Color.R / 255f, fire.Color.G / 255f, fire.Color.B / 255f);
        Vector3 ambient = atmosphere.Scene.SceneAmbient;
        ColorGrade grade = TimeOfDayGrading.Sample(atmosphere.Clock.Hour, 0f, atmosphere.Scene.Light.Moon, 0f);

        foreach (float distance in new[] { 25f, 30f })
        {
            Vector3 light = ambient + (colour * (2f * LightMapShare * k * WorldLightingPass.LampFalloff(distance / fire.Radius)));

            Vector3 pixel = Composite(s_paving, light, ambient, in grade, stepBack: true);

            HueOf(pixel).Should().BeInRange(lowest, 40f, $"{distance} units away the pixel is {pixel * 255f}");
        }
    }

    [Theory]
    [InlineData(11f, true)]
    [InlineData(19.7f, false)]
    [InlineData(23f, false)]
    public void Composite_AFlame_KeepsItsColoursAtEveryHourAndInRain(float hour, bool rain)
    {
        WorldSky atmosphere = new(hour, 1440f, forcedRain: rain);
        atmosphere.Update(10f);
        Vector3 ambient = atmosphere.Scene.SceneAmbient;
        ColorGrade grade = TimeOfDayGrading.Sample(atmosphere.Clock.Hour, atmosphere.Scene.Light.Rain, atmosphere.Scene.Light.Moon, 0f);

        foreach (ColorRgba colour in FlamePalette.Colors)
        {
            Vector3 drawn = new Vector3(colour.R, colour.G, colour.B) / 255f;

            Vector3 pixel = Composite(drawn, ambient, ambient, in grade, stepBack: true);

            Vector3 off = Vector3.Abs(pixel - drawn) * 255f;
            MathF.Max(off.X, MathF.Max(off.Y, off.Z)).Should().BeLessThanOrEqualTo(12f, $"of {colour.R},{colour.G},{colour.B}");
        }
    }

    [Fact]
    public void Composite_TheShaderPassesTheFlameColoursThroughAsTheCopyDoes()
    {
        string shader = CompositeShader.FragmentSource;

        shader.Should().Contain("vec3(194.0, 66.0, 13.0) / 255.0").And.Contain("vec3(254.0, 249.0, 194.0) / 255.0");
        // The whole block: without the return the flame is graded like the paving.
        string block = string.Join('\n', shader.Split('\n').Select(line => line.Trim()));
        block.Should().Contain(string.Join(
            '\n',
            "for (int i = 0; i < 4; i++)",
            "{",
            "if (all(lessThan(abs(scene - kFlame[i]), vec3(0.5 / 255.0))))",
            "{",
            "FragColor = vec4(scene, 1.0);",
            "return;",
            "}",
            "}"));
        block.IndexOf("return;", StringComparison.Ordinal).Should().BeLessThan(
            block.IndexOf("vec3 c = scene * light;", StringComparison.Ordinal), "nothing of the grade comes before it");
        shader.Should().NotContain("FLAME_COLORS");
    }

    [Theory]
    [InlineData(19.7f)]
    [InlineData(23f)]
    public void Composite_AnUnlitPixel_IsGradedAsBefore(float hour)
    {
        WorldSky atmosphere = At(hour, MoonPhase.FullMoon);
        Vector3 ambient = atmosphere.Scene.SceneAmbient;
        ColorGrade grade = TimeOfDayGrading.Sample(atmosphere.Clock.Hour, 0f, atmosphere.Scene.Light.Moon, 0f);

        Vector3 now = Composite(s_paving, ambient, ambient, in grade, stepBack: true);
        Vector3 before = Composite(s_paving, ambient, ambient, in grade, stepBack: false);

        Vector3.Distance(now, before).Should().BeLessThan(1f / 255f);
    }

    [Fact]
    public void Composite_TheShaderStepsTheGradeBackAsTheCopyDoes()
    {
        string shader = CompositeShader.FragmentSource;

        shader.Should().Contain("vec3 lift = uLift * (1.0 - (0.6 * lit));").And.Contain("vec3 gain = mix(uGain, vec3(1.0), 0.6 * lit);");
    }

    [Theory]
    [InlineData(0.40f, 0.30f, LightMapShare)]
    [InlineData(0.25f, 0.20f, LowShare)]
    public void OneQuad_IsWithinTwoStepsOfTheTwoGlowsItReplaced(float outer, float core, float share)
    {
        for (int i = 0; i < 32; i++)
        {
            float d = i / 31f;
            float two = (outer * (1f - d)) + (core * MathF.Max(0f, 1f - (d / 0.45f)));

            float one = share * WorldLightingPass.LampFalloff(d);

            one.Should().BeApproximately(two, 2f / 255f, $"at {d} of the radius");
        }

        (byte alpha, bool ring) = LampQuads.QuadOf(new PointLight(Vector2.Zero, 100f, new ColorRgba(255, 255, 255), 1f), 1f, share);
        alpha.Should().Be((byte)(255f * share));
        ring.Should().BeFalse();
    }

    [Fact]
    public void EveryStructureWithALightRadius_HasAStationLight()
    {
        string file = Path.Combine(DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory), "resources", "config", "structures.json");
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(file));
        List<StructureKind> shining = [];
        Collect(document.RootElement, shining);

        shining.Should().Contain([StructureKind.Campfire, StructureKind.Fireplace, StructureKind.Chandelier, StructureKind.StarLantern, StructureKind.JackOLantern]);
        foreach (StructureKind kind in shining)
        {
            StationLights.TryGet(kind, out _).Should().BeTrue($"{kind} has a lightRadius");
        }
    }

    [Fact]
    public void Shine_WithReducedFlashes_DoesNotFlicker()
    {
        StationLights.TryGet(StructureKind.Campfire, out StationLight fire);
        RectangleF view = new(-100f, -100f, 200f, 200f);
        List<PointLight> lights = [];
        for (int frame = 0; frame < 120; frame++)
        {
            StationLights.Shine(lights, in fire, Vector2.Zero, frame / 60f, 0.3f, steady: true, in view);
        }

        lights.Select(l => (l.Radius, l.Intensity)).Distinct().Should().ContainSingle();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task HeldTorch_FlickersUnlessFlashesAreReduced(bool reduceFlashes, bool steady)
    {
        const uint HandTorch = 353;
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        await using ConfiguredAsyncDisposable disposal = session.ConfigureAwait(true);
        session.ReplicatedWorld.Simulation = new WorldSimulation(tickRate: 30);
        session.ReplicatedWorld.ChunkWorld = Loaded();
        using (EntityEnteredViewEvent spawn = new()
        {
            NetworkId = 700UL,
            Kind = EntityKind.Player,
            Name = "other",
            PositionX = 100f,
            PositionY = 100f,
            Radius = 8f,
            CurrentHealth = 30f,
            MaxHealth = 30f,
            EquippedWeaponId = (ushort)HandTorch,
        })
        {
            session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(spawn);
        }

        using GeometryCapture capture = new();
        VectorArtLibrary art = VectorArtLibrary.LoadOrDefault() ?? throw new InvalidOperationException("resources/art must be there");
        WorldActorRenderer actors = new(art, new LootDropTracker());
        ImpactPresenter impact = new();
        ImpactFeelOptions feel = ImpactFeelOptions.Default with { ReduceFlashes = reduceFlashes };
        WorldSky atmosphere = At(23f, MoonPhase.FullMoon);
        atmosphere.Feel = new ImpactFeelOptions(ReduceFlashes: reduceFlashes);
        PlayerLightProfile profile = new(210f, new ColorRgba(255, 184, 108), 0.86f, Flicker: true, HasNightVision: false);
        List<PointLight> others = [];
        List<PointLight> own = [];
        for (int frame = 0; frame < 60; frame++)
        {
            float time = frame / 60f;
            _ = capture.Draw(b => actors.DrawRemoteEntity(
                b, session.Figures(), session, in session.RemoteEntities.ToArray()[0], impact, others, new DrawMoment(feel, time, IsNight: true)));
            atmosphere.Update(1f / 60f);
            HeroLantern.Collect(own, Vector2.Zero, in profile, coreless: false, atmosphere.Frame(rich: true));
        }

        (others.Select(l => l.Radius).Distinct().Count() == 1).Should().Be(steady, "the other player's torch");
        (own.Select(l => l.Radius).Distinct().Count() == 1).Should().Be(steady, "the torch in the player's own hand");
    }

    [Fact]
    public void Shine_ALightIsCulledByItsOwnReach()
    {
        StationLights.TryGet(StructureKind.StandingTorch, out StationLight torch);
        RectangleF view = new(0f, 0f, 100f, 100f);
        List<PointLight> lights = [];

        StationLights.Shine(lights, in torch, new Vector2(-(torch.Radius * 1.07f) + 2f, 50f), 0f, 0f, steady: true, in view);
        StationLights.Shine(lights, in torch, new Vector2(-(torch.Radius * 1.07f) - 2f, 50f), 0f, 0f, steady: true, in view);

        lights.Should().ContainSingle();
    }

    [Fact]
    public void PixelFlame_WithReducedMotion_ShowsOnePicture()
    {
        using GeometryCapture capture = new();

        IReadOnlyList<VertexColor> first = capture.Draw(b => PixelFlame.Draw(b, FlameShape.Campfire, new Vector2(16f, 22f), 1.5f, PixelFlame.PictureAt(0f, 0.4f, still: true), false, false));
        IReadOnlyList<VertexColor> later = capture.Draw(b => PixelFlame.Draw(b, FlameShape.Campfire, new Vector2(16f, 22f), 1.5f, PixelFlame.PictureAt(7.31f, 0.4f, still: true), false, false));

        later.Should().Equal(first);
        first.Count.Should().BeLessThanOrEqualTo(24 * 4, "a campfire costs at most 24 quads");
    }

    [Fact]
    public void PixelFlame_AnyOtherFire_CostsAtMostTenQuads()
    {
        using GeometryCapture capture = new();
        foreach (FlameShape shape in new[] { FlameShape.Torch, FlameShape.Hearth, FlameShape.RiftTorch })
        {
            for (int picture = 0; picture < PixelFlame.Pictures; picture++)
            {
                IReadOnlyList<VertexColor> vertices = capture.Draw(b => PixelFlame.Draw(b, shape, Vector2.Zero, 1.5f, picture, true, false));

                vertices.Count.Should().BeLessThanOrEqualTo(10 * 4, $"{shape}");
            }
        }
    }

    [Fact]
    public void CampFire_OnTheTitleScene_HasTheFlameAndPlumeOfTheWorld()
    {
        using GeometryCapture capture = new();
        float cell = CampFigures.FlameLineThickness;
        const float Time = 0.7f;
        IReadOnlyList<VertexColor> title = capture.Draw(b => CampFigures.DrawFlame(b, Time));

        IReadOnlyList<VertexColor> world = capture.Draw(b =>
        {
            PixelFlame.Draw(b, FlameShape.Campfire, Vector2.Zero, cell, PixelFlame.PictureAt(Time, 0f, still: false), lean: false, low: false);
            PixelFlame.DrawPlume(b, Vector2.Zero, cell, Time, 0.3f, default);
        });

        float shift = title.Max(v => v.Position.Y) - world.Max(v => v.Position.Y);
        title.Count.Should().Be(world.Count);
        for (int i = 0; i < title.Count; i++)
        {
            title[i].Color.Should().Be(world[i].Color);
        }

        // Within a cell, because each picture snaps to the grid of cells.
        float.Abs(title.Min(v => v.Position.Y) - (world.Min(v => v.Position.Y) + shift)).Should().BeLessThanOrEqualTo(cell * 2f);
    }

    [Fact]
    public async Task Flames_LieInTheGroundPass_WhichTheHubDrawsBeforeTheFigures()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        await using ConfiguredAsyncDisposable disposal = session.ConfigureAwait(true);
        session.ReplicatedWorld.Simulation = new WorldSimulation(tickRate: 30);
        ChunkWorld2D world = Loaded();
        session.ReplicatedWorld.ChunkWorld = world;
        world.Buildings.ForcePlaceStructure(3, 3, StructureKind.Campfire);
        WorldSky atmosphere = At(23f, MoonPhase.FullMoon);
        using GeometryCapture capture = new();
        List<PointLight> lights = [];

        IReadOnlyList<VertexColor> ground = capture.Draw(
            b => atmosphere.Ground.Draw(b, session, world, lights, atmosphere.Frame(rich: true), new ViewBounds(0f, 0f, 320f, 200f), new GroundUnder(session.Tower)));
        IReadOnlyList<VertexColor> overlay = capture.Draw(b => atmosphere.Overhead.Draw(b, atmosphere.Frame(rich: true), new ViewBounds(0f, 0f, 320f, 200f)));

        ground.Should().Contain(v => IsFlame(v), "the ground of the sky draws the flames");
        overlay.Should().NotContain(v => IsFlame(v));
        string root = DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory);
        string hub = await File.ReadAllTextAsync(Path.Combine(root, "desktop", "Carbon.Desktop.Rendering", "Composition", "WorldSceneRenderer.cs"), CancellationToken.None);
        string land = await File.ReadAllTextAsync(Path.Combine(root, "desktop", "Carbon.Desktop.Rendering", "Composition", "Passes", "LandPass.cs"), CancellationToken.None);
        land.Should().Contain("sky.Ground.Draw(");
        int figures = hub.IndexOf("_standing.Draw(", StringComparison.Ordinal);
        figures.Should().BeGreaterThan(hub.IndexOf("_land.Draw(", StringComparison.Ordinal));
        hub.IndexOf("_land.Draw(", StringComparison.Ordinal).Should().BeGreaterThan(0);
    }

    [Fact]
    public void FlameColours_AreUsedByNoOtherArt()
    {
        string root = DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory);
        List<string> spellings = [];
        foreach (ColorRgba c in FlamePalette.Colors)
        {
            spellings.Add($"#{c.R:X2}{c.G:X2}{c.B:X2}");
            spellings.Add($"0x{c.R:X2}, 0x{c.G:X2}, 0x{c.B:X2}");
            spellings.Add($"({c.R}, {c.G}, {c.B}");
        }

        IEnumerable<string> files = Directory.EnumerateFiles(Path.Combine(root, "desktop"), "*.cs", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(Path.Combine(root, "graphics"), "*.cs", SearchOption.AllDirectories))
            .Concat(Directory.EnumerateFiles(Path.Combine(root, "resources", "art"), "*.json", SearchOption.AllDirectories))
            .Where(path => Path.GetFileName(path) != "FlamePalette.cs");

        List<string> borrowed = [];
        int read = 0;
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            read++;
            borrowed.AddRange(spellings.Where(s => text.Contains(s, StringComparison.OrdinalIgnoreCase)).Select(s => $"{file}: {s}"));
        }

        read.Should().BeGreaterThan(500);
        borrowed.Should().BeEmpty("the composite pass would show such a pixel ungraded");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void StallLamp_InEveryTurn_LiesAtMost68UnitsFromItsTrader(int turns)
    {
        // The 5x4 pavilion of VillagePrefabTemplates: pillars on its corners, the trader behind the counter at (1,0) or (2,0).
        foreach (int traderX in new[] { 1, 2 })
        {
            ChunkWorld2D world = Loaded();
            foreach ((int x, int y) in new[] { (0, 0), (4, 0), (0, 3), (4, 3) })
            {
                (int tx, int ty) = Turned(x, y, turns);
                world.Buildings.ForcePlaceStructure(tx + 5, ty + 5, StructureKind.RoofPillar);
            }

            (int counterX, int counterY) = Turned(traderX, 0, turns);
            Vector2 trader = new((counterX + 5.5f) * TileSize, (counterY + 5.5f) * TileSize);

            StallLampLayout lamps = Hang(world, WorldKind.TownHub);

            lamps.Lanterns.Should().HaveCount(4, "every lamp of a square burns at night");
            lamps.Lamps.Should().ContainSingle();
            Vector2.Distance(lamps.Lamps[0], trader).Should().BeLessThanOrEqualTo(68f);

            // Where each lantern has its own light, the nearest one still reaches the trader from its glass.
            lamps.Lanterns.Min(pillar => Vector2.Distance(new Vector2((pillar.Tx + 0.5f) * TileSize, (pillar.Ty + 0.0625f) * TileSize), trader))
                .Should().BeLessThan(StationLights.StallLamp.Radius);
        }
    }

    [Fact]
    public void Each_lantern_has_its_light_at_its_glass()
    {
        ChunkWorld2D world = Loaded();
        world.Buildings.ForcePlaceStructure(5, 5, StructureKind.RoofPillar);
        world.Buildings.ForcePlaceStructure(9, 5, StructureKind.RoofPillar);
        PillarLampRenderer lamps = new();
        using GeometryCapture capture = new();
        List<PointLight> lights = [];
        FireScene scene = new(1.3f, 1.5f, 0f, true, false, false, true, Wind: default);
        RectangleF view = new(-1000f, -1000f, 2000f, 2000f);

        _ = capture.Draw(b => lamps.Draw(b, world, WorldKind.TownHub, lights, in view, in scene, 1f, rich: true));

        StationLight lamp = StationLights.StallLamp;
        lamp.Color.Should().Be(new ColorRgba(0xFF, 0xB7, 0x66));
        lamp.Radius.Should().Be(112f);
        List<PointLight> expected = [];
        for (int i = 0; i < 2; i++)
        {
            (int tx, int ty) = lamps.Layout.Lanterns[i];
            // Under the cap of the post (prompt 285, D5).
            Vector2 glass = new((tx + 0.5f) * TileSize, (ty + 0.0625f) * TileSize);
            StationLights.Shine(expected, in lamp, glass, 1.3f, AmbientAnimator.Hash01(2003u, i), steady: false, in view);
        }

        lights.Should().BeEquivalentTo(expected);
        lamps.Glass.Shining.Length.Should().Be(2);

        // By day, and before dusk is over, nothing is lit and no glass shines.
        lights.Clear();
        _ = capture.Draw(b => lamps.Draw(b, world, WorldKind.TownHub, lights, in view, in scene, 0.35f, rich: true));
        lights.Should().BeEmpty();
        lamps.Glass.Shining.Length.Should().Be(0);

        // A plain picture has one light for the pair and no second pass.
        _ = capture.Draw(b => lamps.Draw(b, world, WorldKind.TownHub, lights, in view, in scene, 1f, rich: false));
        lights.Should().ContainSingle();
        lamps.Glass.Shining.Length.Should().Be(0);
    }

    [Fact]
    public void Glass_OfTheLastWorld_DoesNotShineInADungeon()
    {
        WorldSky sky = new(22f, 1440f, forcedRain: null);
        using GeometryCapture capture = new();
        sky.Ground.LanternGlass.Add(new Vector2(16f, 16f));
        StillWorld world = new() { WorldKind = WorldKind.Dungeon };
        List<PointLight> lights = [];
        SkyFrame frame = sky.Frame(rich: true);

        _ = capture.Draw(b => sky.Ground.Draw(b, world, world.ChunkWorld, lights, in frame, new ViewBounds(0f, 0f, 640f, 360f), new GroundUnder(world.Tower)));

        sky.Ground.LanternGlass.Shining.Length.Should().Be(0);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Lanterns_WithReducedFlashes_HoldTheirLightSteady(bool steady, bool same)
    {
        ChunkWorld2D world = Loaded();
        world.Buildings.ForcePlaceStructure(5, 5, StructureKind.RoofPillar);
        PillarLampRenderer lamps = new();
        using GeometryCapture capture = new();
        List<PointLight> first = [];
        List<PointLight> later = [];
        RectangleF view = new(-1000f, -1000f, 2000f, 2000f);
        FireScene now = new(1.3f, 1.5f, 0f, true, false, steady, true, Wind: default);
        FireScene then = now with { Time = 2.1f };

        _ = capture.Draw(b => lamps.Draw(b, world, WorldKind.TownHub, first, in view, in now, 1f, rich: true));
        _ = capture.Draw(b => lamps.Draw(b, world, WorldKind.TownHub, later, in view, in then, 1f, rich: true));

        first.SequenceEqual(later).Should().Be(same);
    }

    [Fact]
    public void Lanterns_OfACrowdedView_LightAtMostTwentyFour()
    {
        ChunkWorld2D world = Loaded();
        for (int i = 0; i < 30; i++)
        {
            world.Buildings.ForcePlaceStructure(i % 15 * 2, i / 15 * 8, StructureKind.RoofPillar);
        }

        PillarLampRenderer lamps = new();
        using GeometryCapture capture = new();
        List<PointLight> lights = [];
        FireScene scene = new(1.3f, 1.5f, 0f, true, false, false, true, Wind: default);
        RectangleF view = new(-1000f, -1000f, 2000f, 2000f);

        _ = capture.Draw(b => lamps.Draw(b, world, WorldKind.TownHub, lights, in view, in scene, 1f, rich: true));

        lamps.Layout.Lanterns.Count.Should().Be(30);
        lights.Should().HaveCount(PillarLampRenderer.MostLit);
    }

    [Fact]
    public void Lanterns_HangOnAVillage_AndNotOnAPillarAPlayerBuilt()
    {
        ProceduralWorldGenerator generator = new(1337UL);
        (int x, int y) = LandmarkTile(generator);
        ChunkWorld2D village = new(generator, tileSize: TileSize);
        village.UpdateAroundPosition(new Vector2(x * TileSize, y * TileSize), chunkRadius: 1, evictionRadius: 2);
        village.Buildings.ForcePlaceStructure(x, y, StructureKind.RoofPillar);
        village.Records.SetRecord(x, y, new StructureRecord(StructureOwners.Village, 0, 0, default, StructureKind.None));
        village.Buildings.ForcePlaceStructure(x + 1, y, StructureKind.RoofPillar);
        village.Records.SetRecord(x + 1, y, new StructureRecord(StructureOwners.OwnerIdOf(Guid.Empty), 0, 0, default, StructureKind.None));

        StallLampLayout lamps = Hang(village, WorldKind.Overworld);

        lamps.Lanterns.Should().Equal([(x, y)], "the pillar beside it is a player's, inside the village");

        ChunkWorld2D wild = Loaded();
        (int wx, int wy) = WildTile(generator);
        wild.UpdateAroundPosition(new Vector2(wx * TileSize, wy * TileSize), chunkRadius: 1, evictionRadius: 2);
        wild.Buildings.ForcePlaceStructure(wx, wy, StructureKind.RoofPillar);

        StallLampLayout none = Hang(wild, WorldKind.Overworld);

        none.Lanterns.Should().BeEmpty();
        none.Lamps.Should().BeEmpty();
    }

    private static StallLampLayout Hang(ChunkWorld2D world, WorldKind kind)
    {
        VisibleStructureEffectIndex index = new(StructureKind.RoofPillar);
        _ = index.Refresh(world);
        StallLampLayout layout = new();
        layout.Hang(world, kind, index.GetSpan(StructureKind.RoofPillar));
        return layout;
    }

    private static (int X, int Y) Turned(int x, int y, int turns) => turns switch
    {
        0 => (x, y),
        1 => (3 - y, x),
        2 => (4 - x, 3 - y),
        _ => (y, 4 - x),
    };

    private static ChunkWorld2D Loaded()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL), tileSize: TileSize);
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 2);
        return world;
    }

    private static (int X, int Y) LandmarkTile(ProceduralWorldGenerator generator)
    {
        for (int y = -600; y <= 600; y += 4)
        {
            for (int x = -600; x <= 600; x += 4)
            {
                if (generator.Landmarks.TryGetAt(x, y, out _))
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException("no landmark near the origin");
    }

    private static (int X, int Y) WildTile(ProceduralWorldGenerator generator)
    {
        for (int x = 8; x < 400; x++)
        {
            if (!generator.Landmarks.TryGetAt(x, 8, out _))
            {
                return (x, 8);
            }
        }

        throw new InvalidOperationException("landmarks everywhere");
    }

    private static void Collect(JsonElement element, List<StructureKind> shining)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("lightRadius", out JsonElement radius) && radius.GetDouble() > 0d)
            {
                shining.Add(Enum.Parse<StructureKind>(element.GetProperty("type").GetString()!, ignoreCase: true));
            }

            foreach (JsonProperty property in element.EnumerateObject())
            {
                Collect(property.Value, shining);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                Collect(item, shining);
            }
        }
    }

    private static WorldSky At(float hour, MoonPhase moon)
    {
        WorldSky atmosphere = new(hour, 1440f, forcedRain: false);
        atmosphere.Report.Hear(new ServerSky(Moon: moon));
        atmosphere.Update(0f);
        return atmosphere;
    }

    private static bool IsFlame(VertexColor vertex)
    {
        foreach (ColorRgba colour in FlamePalette.Colors)
        {
            if (vertex.Color == colour.PackedValue)
            {
                return true;
            }
        }

        return false;
    }

    // CompositeShader without its bloom, vignette and dither.
    private static Vector3 Composite(Vector3 scene, Vector3 light, Vector3 ambient, in ColorGrade grade, bool stepBack)
    {
        foreach (ColorRgba flame in FlamePalette.Colors)
        {
            Vector3 off = Vector3.Abs(scene - (new Vector3(flame.R, flame.G, flame.B) / 255f));
            if (MathF.Max(off.X, MathF.Max(off.Y, off.Z)) < 0.5f / 255f)
            {
                return scene;
            }
        }

        Vector3 luma = new(0.2126f, 0.7152f, 0.0722f);
        Vector3 c = scene * light;
        float lit = Math.Clamp((Vector3.Dot(light, luma) - Vector3.Dot(ambient, luma)) * 2.5f, 0f, 1f);
        float lum = Vector3.Dot(c, luma);
        if (lum > 0.7f)
        {
            float d = lum - 0.7f;
            c *= (0.7f + (0.3f * d / (d + 0.3f))) / lum;
        }

        float back = stepBack ? 0.6f * lit : 0f;
        Vector3 lift = grade.Lift * (1f - back);
        Vector3 gain = Vector3.Lerp(grade.Gain, Vector3.One, back);
        c = lift + (c * (gain - lift));
        c = ((c - new Vector3(0.5f)) * grade.Contrast) + new Vector3(0.5f);
        float grey = Vector3.Dot(c, luma);
        float saturation = float.Lerp(grade.Saturation, MathF.Max(grade.Saturation, 1.04f), lit);
        return Vector3.Clamp(Vector3.Lerp(new Vector3(grey), c, saturation), Vector3.Zero, Vector3.One);
    }

    private static float HueOf(Vector3 c)
    {
        float max = MathF.Max(c.X, MathF.Max(c.Y, c.Z));
        float range = max - MathF.Min(c.X, MathF.Min(c.Y, c.Z));
        float hue = max == c.X ? (c.Y - c.Z) / range : max == c.Y ? 2f + ((c.Z - c.X) / range) : 4f + ((c.X - c.Y) / range);
        return ((hue * 60f) + 360f) % 360f;
    }
}
