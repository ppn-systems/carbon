// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Contracts.Maps.Environment;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Character.Skills;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Elements.Bars;
using Carbon.Desktop.Hud.Status.StatusEffects;
using Carbon.Desktop.Hud.Status.Vitals;
using Carbon.Desktop.Hud.Status.Water;
using Carbon.Desktop.Networking.Player.Activities;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Composition;
using Carbon.Desktop.Rendering.Water;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using Carbon.Progression.Skills;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>ADR-032 D13: the underwater view, the oxygen bar and the swimming poses.</summary>
public sealed class UnderwaterViewTests
{
    private const float Tile = 32f;

    [Theory]
    [InlineData(SwimState.Walking)]
    [InlineData(SwimState.Wading)]
    public void For_OutOfDeepWater_ChangesNeitherVeilNorLight(SwimState state)
    {
        WaterView water = new(state, WaterDepthTier.Shallow, 0.03f, 30f, 30f);

        UnderwaterLook.For(in water, night: 0f).IsVisible.Should().BeFalse("wading or walking is not under water");
        DepthLight.For(in water).Apply(Vector3.One).Should().Be(Vector3.One);
    }

    [Fact]
    public void For_SwimmingOnTheSurface_DrawsNothingOverTheScreen()
    {
        WaterView water = new(SwimState.Swimming, WaterDepthTier.Medium, 0.07f, 30f, 30f);

        UnderwaterLook look = UnderwaterLook.For(in water, night: 0f);

        look.IsVisible.Should().BeFalse("at the surface the water is in the world");
        look.Fog.A.Should().Be(0, "the view is not fogged on the surface");
        look.ShaftStrength.Should().Be(0f);
        DepthLight.For(in water).Apply(Vector3.One).Should().Be(Vector3.One, "the surface is in daylight");
    }

    [Theory]
    [InlineData(WaterDepth.DeepFrom, 0f, 30, 140, 0.66f)]
    [InlineData(WaterDepth.MaxDepth, 0f, 60, 205, 0.38f)]
    public void For_Diving_HoldsTheVeilToItsLimits(float depth, float night, int tint, int fog, float radius)
    {
        UnderwaterLook look = UnderwaterLook.For(Diving(depth), night);

        look.IsVisible.Should().BeTrue();
        look.Tint.A.Should().Be((byte)tint);
        look.Fog.A.Should().Be((byte)fog);
        look.ClearRadiusFraction.Should().BeApproximately(radius, 0.001f);
    }

    [Fact]
    public void For_Diving_TurnsTheFogFromDayBlueToNightBlue()
    {
        UnderwaterLook day = UnderwaterLook.For(Diving(0.15f), night: 0f);
        UnderwaterLook night = UnderwaterLook.For(Diving(0.15f), night: 1f);

        (day.Fog.R, day.Fog.G, day.Fog.B).Should().Be((16, 62, 92));
        (night.Fog.R, night.Fog.G, night.Fog.B).Should().Be((7, 27, 42));
    }

    [Fact]
    public void For_Diving_LetsShaftsInOnlyByDayAboveTheAbyss()
    {
        UnderwaterLook.For(Diving(0.12f), night: 0f).ShaftStrength.Should().Be(1f);
        UnderwaterLook.For(Diving(0.12f), night: 1f).ShaftStrength.Should().Be(0f, "there is no sun at night");
        UnderwaterLook.For(Diving(WaterDepth.AbyssFrom), night: 0f).ShaftStrength.Should().Be(0f, "no daylight reaches the abyss");
    }

    // The luminance a pixel of the deep bed ends up with: under the water, lit by the scene's light, then covered by the tint, in the clear
    // middle of the view and at the fogged edge. Each dive step must be darker than the one above at every hour, and no
    // light may fall below the floor of the deep.
    [Theory]
    [InlineData(MoonPhase.FullMoon, false)]
    [InlineData(MoonPhase.NewMoon, false)]
    [InlineData(MoonPhase.FullMoon, true)]
    [InlineData(MoonPhase.NewMoon, true)]
    public void ShownLuminance_AtEveryHour_FallsWithDepthAndTheLightNeverGoesUnderTheFloor(MoonPhase moon, bool nightVision)
    {
        WorldSky atmosphere = new(12f, 600f, forcedRain: false);
        atmosphere.Report.Hear(new ServerSky(Moon: moon));
        atmosphere.Scene.NightVisionActive = nightVision;
        for (int hour = 0; hour < 24; hour++)
        {
            atmosphere.Clock.SyncTo(hour);
            atmosphere.Enter(WorldKind.Dungeon); // snaps the next overworld frame to its hour
            atmosphere.Enter(WorldKind.Overworld);
            atmosphere.Update(0f);
            float night = SkyLightRule.NightDepthAt(hour);
            float previousCentre = float.MaxValue;
            float previousEdge = float.MaxValue;
            float topCentre = 0f;
            for (float depth = WaterDepth.DeepFrom; depth <= WaterDepth.MaxDepth; depth += 0.01f)
            {
                WaterView water = Diving(depth);
                atmosphere.Scene.Depth = DepthLight.For(in water);
                Vector3 light = atmosphere.Scene.SceneAmbient;
                UnderwaterLook look = UnderwaterLook.For(in water, night);

                // The bed of the deep as the terrain draws it, under the water laid over it.
                Vector3 bed = Over(new Vector3(10f, 28f, 47f), WaterBody.ColorFor(in water, night, nightVision));
                Vector3 centre = Over(bed * Vector3.Min(light, Vector3.One), look.Tint);
                Vector3 edge = Over(centre, look.Fog);

                light.X.Should().BeGreaterThanOrEqualTo(0.11f);
                light.Y.Should().BeGreaterThanOrEqualTo(0.18f);
                light.Z.Should().BeGreaterThanOrEqualTo(0.27f);
                // Half a level of slack: the colours laid over one another are whole bytes.
                Luminance(centre).Should().BeLessThanOrEqualTo(previousCentre + 0.5f, $"{depth:F2} deep at {hour} h must not be lighter than above");
                Luminance(edge).Should().BeLessThanOrEqualTo(previousEdge + 0.5f, $"the fog {depth:F2} deep at {hour} h");
                topCentre = depth == WaterDepth.DeepFrom ? Luminance(centre) : topCentre;
                previousCentre = Luminance(centre);
                previousEdge = Luminance(edge);
            }

            previousCentre.Should().BeLessThan(topCentre - 1f, $"the abyss floor at {hour} h is darker than the top of deep water");
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Veil_WithReducedMotion_HoldsTheShaftsStill(bool reduce)
    {
        using GeometryCapture capture = new();
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.LocalWater.Returns(Diving(0.12f));
        UnderwaterVeilElement veil = new(new HudSurface(new HudUiState(), SettingsFiles.With(files => files.Settings.Settings.Display.ReduceMotion = reduce), null!));
        HudFrame frame = new(world, null!, capture.Batch, null!, null, 0f, 1280, 720, null, null);

        // The shafts start on the top edge, where no bubble reaches.
        System.Numerics.Vector2[] Shafts(float time) =>
        [
            .. capture.Draw(_ => veil.DrawGeometry(frame with { AnimTime = time }))
                .Where(v => (v.Color & 0x00FFFFFF) == (new ColorRgba(191, 233, 245).PackedValue & 0x00FFFFFF) && (v.Color >> 24) is > 0 and <= 18 && v.Position.Y == 0f) // the heads, on the top edge
                .Select(v => v.Position),
        ];

        System.Numerics.Vector2[] first = Shafts(0f);
        first.Should().NotBeEmpty();
        Shafts(5f).SequenceEqual(first).Should().Be(reduce);
    }

    [Fact]
    public void Veil_TakesTheDepthOfTheNightFromTheScene_NotFromTheServersHour()
    {
        using GeometryCapture capture = new();
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.LocalWater.Returns(Diving(0.15f));
        world.Sky.TimeHour.Returns(12f);
        UnderwaterVeilElement veil = new(new HudSurface(new HudUiState(), PlayerFiles.InMemory(), null!));
        HudFrame frame = new(world, null!, capture.Batch, null!, null, 0f, 1280, 720, null, null);

        uint[] day = [.. capture.Draw(_ => veil.DrawGeometry(frame)).Select(v => v.Color)];
        uint[] night = [.. capture.Draw(_ => veil.DrawGeometry(frame with { NightDepth = 1f })).Select(v => v.Color)];

        night.Should().NotEqual(day);
    }

    [Fact]
    public void SceneAmbient_DivingAtNoon_IsTakenDownRedFirstAndNightVisionHoldsItsFloor()
    {
        WorldSky atmosphere = new(12f, 600f, forcedRain: false);
        atmosphere.Update(0f);
        Vector3 above = atmosphere.Scene.SceneAmbient;

        atmosphere.Scene.Depth = DepthLight.For(Diving(WaterDepth.MaxDepth));
        Vector3 floor = atmosphere.Scene.SceneAmbient;

        floor.X.Should().BeApproximately(above.X * 0.24f, 0.001f);
        floor.Y.Should().BeApproximately(above.Y * 0.42f, 0.001f);
        floor.Z.Should().BeApproximately(above.Z * 0.56f, 0.001f);
        atmosphere.Scene.Gloom.Should().Be(1f, "lamps show on the abyss floor even at noon");

        atmosphere.Scene.NightVisionActive = true;

        atmosphere.Scene.SceneAmbient.Should().Be(Vector3.Max(floor, new Vector3(0.52f)));
    }

    [Fact]
    public void Gloom_DryAtNoon_IsZeroSoNoLampShows()
    {
        WorldSky atmosphere = new(12f, 600f, forcedRain: false);
        atmosphere.Update(0f);

        atmosphere.Scene.Gloom.Should().Be(0f);
    }

    [Theory]
    [InlineData(SwimState.Walking, 30f, false)]
    [InlineData(SwimState.Walking, 12f, true)]
    [InlineData(SwimState.Swimming, 30f, false)]
    [InlineData(SwimState.Diving, 30f, true)]
    [InlineData(SwimState.Diving, 3f, true)]
    public void ShowsOxygen_DivingOrNotYetRefilled_ShowsTheBar(SwimState state, float oxygen, bool expected) =>
        new WaterView(state, WaterDepthTier.Deep, 0.12f, oxygen, 30f).ShowsOxygen.Should().Be(expected);

    [Fact]
    public void ShowsOxygen_BeforeTheServerSentTheBreath_HidesTheBar() =>
        new WaterView(SwimState.Diving, WaterDepthTier.Deep, 0.12f, 0f, 0f).ShowsOxygen.Should().BeFalse();

    [Fact]
    public void Label_AirLeftAndOutOfAir_ReadsTheLocalizedText()
    {
        OxygenBarWidget bar = new();

        bar.Label(new WaterView(SwimState.Diving, WaterDepthTier.Deep, 0.12f, 12.2f, 30f)).Should().Contain("13");
        string drowning = bar.Label(new WaterView(SwimState.Diving, WaterDepthTier.Deep, 0.12f, 0f, 30f));
        drowning.Should().Be(GameText.Get("water.out_of_air"));
        drowning.Should().NotBe("water.out_of_air", "the key must exist in the locale files");
    }

    [Theory]
    [InlineData(1024, 640)]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1440)]
    public void GetOxygenBarRect_SitsAboveTheVitalsClearOfTheHotbarStatusStripAndColumn(int width, int height)
    {
        RectangleF bar = HudBarLayout.GetOxygenBarRect(width, height);
        RectangleF emptySkillBar = HudBarLayout.GetSkillBarFrameRect(width, height, visibleSlotCount: 0);
        RectangleF fullSkillBar = HudBarLayout.GetSkillBarFrameRect(width, height, HudBarLayout.SkillBarSlotCount);
        float vitalsTop = HudBarLayout.GetVitalsTop(height);
        RectangleF hotbarCard = new(((width - 526f) * 0.5f) - 7f, height - 54f - 16f - 7f, 526f + 14f, 54f + 14f);

        emptySkillBar.Width.Should().Be(0f, "no bar renders when no skills are assigned");
        bar.Bottom.Should().BeLessThan(fullSkillBar.Y, "the oxygen bar sits above the skill bar and vitals cluster");
        fullSkillBar.X.Should().Be(HudBarLayout.GetVitalsStartX(width), "the 9-slot skill bar aligns left with the Level / HP / MP vitals row");
        fullSkillBar.Bottom.Should().BeApproximately(vitalsTop - HudColumnLayout.Gap, 0.5f, "sits right above the Level / HP / MP vitals row");
        Overlaps(fullSkillBar, hotbarCard).Should().BeFalse("skill bar above vitals never overlaps the centered hotbar");
        Overlaps(bar, fullSkillBar).Should().BeFalse();
        Overlaps(bar, hotbarCard).Should().BeFalse();
        Overlaps(bar, HudColumnLayout.GetStatusStripRect(width, showMinimap: true, StatusEffectStripLayout.MaxRows)).Should().BeFalse();
        Overlaps(bar, HudColumnLayout.GetMinimapFrameRect(width)).Should().BeFalse();
        (bar.X + (bar.Width * 0.5f)).Should().BeApproximately(width * 0.5f, 1f, "the bar is centred like the vitals");
    }

    [Fact]
    public void MainHud_DrawsTheUnderwaterVeilFirstAndTheOxygenBarWithTheHud()
    {
        Type[] main = HudLists.Of(c => c.MainHud);

        main[0].Should().Be<UnderwaterVeilElement>("the filter covers the world but not the HUD drawn after it");
        main.Should().Contain(typeof(OxygenBarElement));
    }

    [Fact]
    public void ViewAt_AfterAnOxygenSync_CarriesTheServersBreathAndThePredictedDepth()
    {
        WaterSession water = new();
        using PlayerOxygenChangedEvent sync = new() { OxygenMs = 12_500U, MaxOxygenMs = 30_000U };
        water.OnPlayerOxygenChangedEvent(sync);
        ChunkWorld2D world = CreateLake();

        WaterView view = water.ViewAt(world, Centre(10));

        view.OxygenSeconds.Should().Be(12.5f);
        view.MaxOxygenSeconds.Should().Be(30f);
        view.SwimState.Should().Be(SwimState.Diving, "the swim state follows the terrain under the predicted position at once");
        view.Tier.Should().Be(WaterDepthTier.Deep);
        water.ViewAt(world, Centre(3)).SwimState.Should().Be(SwimState.Walking);
    }

    [Fact]
    public void Resolve_SwimmingAndDiving_SinkThePlayerToTheShouldersOrUnderTheSurface()
    {
        ChunkWorld2D world = CreateLake();

        WadingRenderer.Wade swim = WadingRenderer.Resolve(world, Centre(8), 36f, 7f);
        WadingRenderer.Wade dive = WadingRenderer.Resolve(world, Centre(10), 36f, 7f);
        WadingRenderer.Wade dry = WadingRenderer.Resolve(world, Centre(3), 36f, 7f);

        swim.State.Should().Be(SwimState.Swimming);
        swim.Sink.Should().BeApproximately(WadingRenderer.SwimSinkFraction * 36f, 0.01f);
        dive.State.Should().Be(SwimState.Diving);
        dive.IsWading.Should().BeTrue("a diver is drawn in the water, not standing on it");
        dry.IsWading.Should().BeFalse();
        ActorClipResolver.SwimClip(swim.State).Should().Be("swim");
        ActorClipResolver.SwimClip(dive.State).Should().Be("dive");
        ActorClipResolver.SwimClip(SwimState.Wading).Should().BeNull("waders walk");
    }

    [Fact]
    public void BaseHero_HasTheSwimAndDiveClipsTheRendererAsksFor()
    {
        using JsonDocument rig = JsonDocument.Parse(File.ReadAllText(Path.Combine(FindRepoRoot(), "resources", "art", "characters", "base_hero.cvg.json")));
        JsonElement animations = rig.RootElement.GetProperty("animations");

        foreach (SwimState state in new[] { SwimState.Swimming, SwimState.Diving })
        {
            string clip = ActorClipResolver.SwimClip(state)!;
            animations.TryGetProperty(clip, out JsonElement found).Should().BeTrue($"base_hero needs a '{clip}' clip");
            found.GetProperty("loop").GetBoolean().Should().BeTrue("strokes repeat");
        }
    }

    [Fact]
    public async Task SkillBar_RendersOnlyAssignedUnlockedSlotsAboveVitalsLeft()
    {
        SubstituteWorldSession fake = new();
        try
        {
            SkillBarWidget widget = new();

            // 0 equipped skills -> zero-width frame and no hit-testable slot above Level/HP/MP.
            HudBarLayout.GetSkillBarFrameRect(1920, 1080, 0).Width.Should().Be(0f);
            float expectedX = HudBarLayout.GetVitalsStartX(1920);
            float expectedBottom = HudBarLayout.GetVitalsTop(1080) - HudColumnLayout.Gap;
            widget.TryHitTestSkill(fake, new Vector2(expectedX + 12f, expectedBottom - 12f), 1920, 1080, out _).Should().BeFalse();

            // Assign skills to sparse high indices (slot 2 and slot 7) -> compacts to 2 visible slots above Level/HP/MP.
            fake.Inner.Growth.GetSkillRank(SkillCatalog.WhirlwindId).Returns((byte)1);
            fake.Inner.Growth.GetSkillRank(TestSkillIds.IronAegisId).Returns((byte)1);
            fake.EquippedSkills[2] = SkillCatalog.WhirlwindId;
            fake.EquippedSkills[7] = TestSkillIds.IronAegisId;

            RectangleF frame2 = HudBarLayout.GetSkillBarFrameRect(1920, 1080, 2);
            frame2.X.Should().BeApproximately(expectedX, 0.01f);
            frame2.Bottom.Should().BeApproximately(expectedBottom, 0.01f);

            RectangleF vis0 = HudBarLayout.GetSkillBarSlotRect(in frame2, 0, 1920);
            RectangleF vis1 = HudBarLayout.GetSkillBarSlotRect(in frame2, 1, 1920);
            RectangleF frame9 = HudBarLayout.GetSkillBarFrameRect(1920, 1080, 9);
            RectangleF vis2 = HudBarLayout.GetSkillBarSlotRect(in frame9, 2, 1920);

            widget.TryHitTestSkill(fake, new Vector2(vis0.X + (vis0.Width * 0.5f), vis0.Y + (vis0.Height * 0.5f)), 1920, 1080, out ushort id0).Should().BeTrue();
            id0.Should().Be(SkillCatalog.WhirlwindId);
            widget.TryHitTestSkill(fake, new Vector2(vis1.X + (vis1.Width * 0.5f), vis1.Y + (vis1.Height * 0.5f)), 1920, 1080, out ushort id1).Should().BeTrue();
            id1.Should().Be(TestSkillIds.IronAegisId);
            widget.TryHitTestSkill(fake, new Vector2(vis2.X + (vis2.Width * 0.5f), vis2.Y + (vis2.Height * 0.5f)), 1920, 1080, out _).Should().BeFalse("unassigned slots stay hidden");
        }
        finally
        {
            await ((IAsyncDisposable)fake).DisposeAsync().ConfigureAwait(true);
        }
    }

    [Theory]
    [InlineData(72, 262, "72/262")]
    [InlineData(999, 999, "999/999")]
    [InlineData(1000, 1000, "1K/1K")]
    [InlineData(1275, 1275, "1.2K/1.2K")]
    [InlineData(2814, 2814, "2.8K/2.8K")]
    [InlineData(12000, 12500, "12K/12.5K")]
    public void VitalsCluster_FormatsCompactThousandRatios(int current, int max, string expected)
    {
        Span<char> buffer = stackalloc char[24];
        string actual = new(VitalsClusterWidget.FormatCompactRatio(buffer, current, max));
        actual.Should().Be(expected);
    }

    private static bool Overlaps(RectangleF a, RectangleF b) =>
        a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height;

    private static WaterView Diving(float depth) => new(SwimState.Diving, WaterDepth.TierOf(depth), depth, 20f, 30f);

    private static Vector3 Over(Vector3 below, ColorRgba above) =>
        Vector3.Lerp(below, new Vector3(above.R, above.G, above.B), above.A / 255f);

    private static float Luminance(Vector3 color) => (0.2126f * color.X) + (0.7152f * color.Y) + (0.0722f * color.Z);

    private static Vector2 Centre(int tx) => new((tx + 0.5f) * Tile, 8.5f * Tile);

    // Land to x = 5, then Shallow (6..7), Medium (8), Deep (9..12) water in rows 4..12 of chunk (0, 0).
    private static ChunkWorld2D CreateLake()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(99UL), tileSize: Tile);
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 3);
        Chunk2D chunk = world.Chunks.GetOrCreate(0, 0);
        _ = chunk.Props.RemoveAll(static _ => true);
        for (int y = 2; y <= 14; y++)
        {
            for (int x = 2; x <= 15; x++)
            {
                float depth = y is < 4 or > 12 || x <= 5 || x >= 13 ? 0f : x <= 7 ? 0.03f : x == 8 ? 0.07f : 0.15f;
                BiomeKind biome = depth > 0f ? WaterDepth.BiomeFor(WaterDepth.TierOf(depth)) : BiomeKind.LushPlains;
                float elevation = depth > 0f ? WaterDepth.ToElevation(depth) : 0.5f;
                chunk.SetTile(x, y, new MapTile(biome, elevation, 0.5f, 0.5f, BiomeProperties.Get(biome).IsSolid, Variant: 0));
            }
        }

        return world;
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Carbon.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
