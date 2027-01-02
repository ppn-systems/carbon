// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Sprites;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Carbon.App.Hud.Minimap.WorldMap;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Hud.Elements.Trackers;
using Carbon.App.Hud.Status.Targeting;
using Carbon.App.Hud.Status;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Testing;
using Carbon.App.Hud.Composition;
using Carbon.App.VectorArt;
using Carbon.Graphics.OpenGL.Device;
using Silk.NET.OpenGL;
using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Common.Toasts;
using Carbon.App.Hud.Banners;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Minimap.Land;
using Carbon.App.Ui.Menu;
using Carbon.App.Ui.Skin;
using Carbon.Contracts.Entities.Death;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The one mood of the underworld: when it is there, and that it never takes away from what the interface says.</summary>
[Collection("GameText")]
public sealed class UnderworldMoodTests
{
    private const float Step = 1f / 60f;

    private static readonly ChunkWorld2D s_surface = new(new ProceduralWorldGenerator(1337UL), 32f);
    private static readonly ChunkWorld2D s_deep = new(new UnderworldWorldGenerator(new ProceduralWorldGenerator(1337UL)), 32f);

    private readonly UnderworldSense _sense = new();
    private readonly IWorldTerrainView _terrain = Substitute.For<IWorldTerrainView>();
    private readonly DisplaySettings _display = new();

    [Fact]
    public void Step_OnTheSurfaceAndInAMine_StaysNeutral()
    {
        ChunkWorld2D mine = new(new CavernWorldGenerator(new ProceduralWorldGenerator(1337UL)), 32f);
        foreach (ChunkWorld2D world in new[] { s_surface, mine })
        {
            this.Pass(world, dread: 1f, seconds: 10f);

            _sense.Mood.IsNeutral.Should().BeTrue();
            _sense.Mood.Dread.Should().Be(0f);
            _sense.Land.Should().BeNull();
        }
    }

    [Fact]
    public void Step_ComingDown_SetsInWithinItsTimeAndNotAtOnce()
    {
        this.Pass(s_deep, dread: 0.4f, seconds: UnderworldSense.SetInSeconds / 2f);
        _sense.Mood.Depth.Should().BeApproximately(0.5f, 0.02f);

        this.Pass(s_deep, dread: 0.4f, seconds: (UnderworldSense.SetInSeconds / 2f) + 0.1f);
        _sense.Mood.Depth.Should().Be(1f);
        _sense.Mood.Dread.Should().Be(0.4f);
        _sense.Land.Should().NotBeNull();
    }

    [Fact]
    public void Step_AtAnAscent_LetsGoWithinItsTime()
    {
        this.Pass(s_deep, dread: 0.4f, seconds: 5f);

        this.Pass(s_surface, dread: 0f, seconds: UnderworldSense.LetGoSeconds + 0.1f);

        _sense.Mood.IsNeutral.Should().BeTrue();
    }

    [Fact]
    public void Step_WhileNoWorldIsThere_HoldsTheMood()
    {
        this.Pass(s_deep, dread: 0.4f, seconds: 5f);

        // A journey and a lost link: the world is gone for a while, then it is the same land again.
        this.Pass(world: null, dread: 0f, seconds: 10f);
        _sense.Mood.Depth.Should().Be(1f);
        _sense.Mood.Dread.Should().Be(0.4f);

        this.Pass(s_deep, dread: 0.4f, seconds: Step);
        _sense.Mood.Depth.Should().Be(1f);
    }

    [Fact]
    public void Step_DreadEndingAtOnce_TheMoodStillLetsItGoSlowly()
    {
        this.Pass(s_deep, dread: 1f, seconds: 5f);

        this.Pass(s_deep, dread: 0f, seconds: Step);

        _sense.Mood.Dread.Should().BeGreaterThan(0.9f);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(255, 255, 255)]
    [InlineData(240, 120, 40)]
    public void Glass_UnderEveryTextColour_ReadsNoWorseThanAboveGround(byte red, byte green, byte blue)
    {
        ColorRgba behind = new(red, green, blue, 255);
        UnderworldMood mood = new(1f, 1f);
        ColorRgba[] texts =
        [
            UiPalette.TextPrimary, UiPalette.TextMuted, UiPalette.TextWarm, UiPalette.KeyHintText, UiPalette.ManaText, UiPalette.DiamondText,
            UiPalette.DangerText, UiPalette.SuccessText, UiPalette.GoldText, UiPalette.EmberLight,
        ];
        ColorRgba[] glasses = [UiPalette.PlateGlass, UiPalette.GlassWindow, UiPalette.CardSolid];

        foreach (ColorRgba glass in glasses)
        {
            foreach (ColorRgba text in texts)
            {
                double above = MenuPalette.ContrastRatio(Opaque(text), Over(glass, behind));
                double below = MenuPalette.ContrastRatio(Opaque(text), Over(mood.Glass(glass), behind));

                below.Should().BeGreaterThanOrEqualTo(above, $"text {text} on {glass} over {behind}");
            }
        }
    }

    [Fact]
    public void Draw_WithReduceMotion_NothingBreathesOrCreeps()
    {
        UnderworldMood first = new(1f, 1f, seconds: 1f, stillMotion: true);
        UnderworldMood later = new(1f, 1f, seconds: 3.25f, stillMotion: true);

        first.Breath.Should().Be(0f);
        later.Breath.Should().Be(0f);
        for (int column = 0; column < 40; column++)
        {
            DreadEdge.Depth(in first, 0, column).Should().Be(DreadEdge.Depth(in later, 0, column));
            UnknownDark.Stir(in first, column, 3).Should().Be(UnknownDark.Stir(in later, column, 3));
        }
    }

    [Fact]
    public void Coal_WithReduceFlashes_BurnsEvenly()
    {
        UnderworldMood first = new(1f, 0.5f, seconds: 1f, steadyLight: true);
        UnderworldMood later = new(1f, 0.5f, seconds: 3.25f, steadyLight: true);
        ColorRgba even = first.Coal(UiPalette.Ember, 0);

        for (int cell = 0; cell < 20; cell++)
        {
            first.Coal(UiPalette.Ember, cell).Should().Be(even);
            later.Coal(UiPalette.Ember, cell).Should().Be(even);
        }

        UnderworldMood alive = new(1f, 0.5f, seconds: 1f);
        alive.Coal(UiPalette.Ember, 0).Should().NotBe(alive.Coal(UiPalette.Ember, 1));
    }

    [Fact]
    public void Depth_WithMoreDread_ReachesFurtherIn()
    {
        UnderworldMood calm = new(1f, 0f);
        UnderworldMood afraid = new(1f, 1f);

        for (int column = 0; column < 40; column++)
        {
            DreadEdge.Depth(in afraid, 0, column).Should().BeGreaterThan(DreadEdge.Depth(in calm, 0, column));
        }
    }

    [Fact]
    public void Draw_AboveGroundOrAtLowHealth_LaysNoDarkAtTheEdge()
    {
        using GeometryCapture capture = new();
        UnderworldMood mood = new(1f, 1f);

        capture.Draw(batch => DreadEdge.Draw(batch, UnderworldMood.Neutral, 1280, 720, default, 0f)).Should().BeEmpty();
        capture.Draw(batch => DreadEdge.Draw(batch, in mood, 1280, 720, default, 0.5f)).Should().BeEmpty();
        capture.Draw(batch => DreadEdge.Draw(batch, in mood, 1280, 720, default, 0f)).Should().NotBeEmpty();
    }

    [Fact]
    public void Draw_WhereAnActorStandsAtTheEdge_LeavesThemUncovered()
    {
        using GeometryCapture capture = new();
        UnderworldMood mood = new(1f, 1f);
        RectangleF actor = new(0f, 300f, 64f, 96f);

        IReadOnlyList<Carbon.Graphics.Batching.Vertices.VertexColor> drawn =
            capture.Draw(batch => DreadEdge.Draw(batch, in mood, 1280, 720, [actor], 0f));

        // Every cell is a quad of four vertices.
        for (int i = 0; i < drawn.Count; i += 4)
        {
            float left = Math.Min(drawn[i].Position.X, drawn[i + 2].Position.X);
            float right = Math.Max(drawn[i].Position.X, drawn[i + 2].Position.X);
            float top = Math.Min(drawn[i].Position.Y, drawn[i + 2].Position.Y);
            float bottom = Math.Max(drawn[i].Position.Y, drawn[i + 2].Position.Y);
            (left < actor.Right && actor.X < right && top < actor.Bottom && actor.Y < bottom).Should().BeFalse();
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void Omen_OfEveryLand_IsWritten(string language)
    {
        Localizer localizer = EnglishText.Create();
        _ = localizer.SetLanguage(language);

        foreach (string land in new[] { "glowcap_forest", "sunless_shore", "crystal_forest", "sea_of_fire" })
        {
            for (int line = 1; line <= DeepArrivalWidget.Lines; line++)
            {
                string key = $"underworld.{land}.omen_{line}";

                localizer.TryGet(key, out string text).Should().BeTrue(key);
                text.Should().NotBeNullOrWhiteSpace();
                if (language != "en")
                {
                    // A line that fell back to English is not written.
                    text.Should().NotBe(EnglishText.Create().TryGet(key, out string english) ? english : string.Empty);
                }
            }
        }
    }

    [Fact]
    public void Finger_AtHighDread_ReachesFarInButNoFurtherThanItsShare()
    {
        UnderworldMood calm = new(1f, 0.15f, stillMotion: true);
        UnderworldMood afraid = new(1f, 1f, stillMotion: true);
        const int Most = (int)(720 * DreadEdge.FingerShare / DreadEdge.Cell);
        int longest = 0;

        for (int column = 0; column < 80; column++)
        {
            DreadEdge.Finger(in calm, 0, column, Most).Should().Be(0);
            int reach = DreadEdge.Depth(in afraid, 0, column) + DreadEdge.Finger(in afraid, 0, column, Most);
            reach.Should().BeLessThanOrEqualTo(Most);
            longest = Math.Max(longest, reach);
        }

        longest.Should().BeGreaterThan(Most * 3 / 4);
    }

    [Fact]
    public void Sides_WhereTheAtlasHoldsNoNeighbour_IsTheUnexplored()
    {
        UnknownDark dark = new(2);
        byte[] explored = new byte[Carbon.Maps.Data.Chunk2D.Size * Carbon.Maps.Data.Chunk2D.Size * 4];
        explored.AsSpan().Fill(255);
        dark.Read(0, explored);
        dark.Read(1, explored);
        int last = (Carbon.Maps.Data.Chunk2D.Size / UnknownDark.CellTiles) - 1;

        // Slot 1 lies to the east; nothing was explored to the west, the north or the south.
        UnknownDark.Chunk chunk = new(0, 0, 0, -1, 1, -1, -1);

        dark.Sides(in chunk, 0, 5).Should().Be(1);
        dark.Sides(in chunk, last, 5).Should().Be(0);
        dark.Sides(in chunk, 5, 0).Should().Be(4);
        dark.Sides(in chunk, 5, 5).Should().Be(0);
    }

    [Fact]
    public void GetText_UnderTheGround_PutsATitleOverTheSameCause()
    {
        ILocalizer previous = GameText.Current;
        GameText.Current = EnglishText.Create();
        try
        {
            DeathScreenWidget widget = new();
            DeathView death = new(DeathCause.Drowning, 0);

            DeathScreenText above = widget.GetText(in death, pending: false);
            DeathScreenText below = widget.GetText(in death, pending: false, below: true);

            above.Title.Should().BeEmpty();
            below.Title.Should().Be(GameText.Get("underworld.death.title"));
            below.Cause.Should().Be(above.Cause);
        }
        finally
        {
            GameText.Current = previous;
        }
    }

    [Fact]
    public void Arrange_TheNameOfALand_StandsInTheUpperThird()
    {
        TopCardStack stack = new();

        stack.Arrange(new TopCards { Deep = new TopCard(300f, DeepArrivalWidget.Height) }, sideReach: 400f, viewportHeight: 720, frameDt: Step);

        stack.Deep.Should().BeInRange(720f * 0.2f, 720f / 3f);
    }

    [Fact]
    public void Light_OfTheLettersOfAName_IsNotAllTheSameNorTheLevel()
    {
        float[] lights = [.. Enumerable.Range(0, 12).Select(DeepArrivalWidget.Light)];
        float[] levels = [.. Enumerable.Range(0, 12).Select(DeepArrivalWidget.Level)];

        lights.Distinct().Should().HaveCountGreaterThan(1);
        levels.Distinct().Should().HaveCountGreaterThan(1);
        lights.Should().OnlyContain(light => light >= 0.7f, "a letter is read before it is a flame");
    }

    [Fact]
    public void Update_BehindTheFilmOfAClimb_NamesTheLandOnlyAfterIt()
    {
        StillWorld world = new(generator: new UnderworldWorldGenerator(new ProceduralWorldGenerator(1337UL))) { WorldId = "caverns" };
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using HudOverlay hud = new(
            ShownWorldSession.Over(world), device, new HudStores(string.Empty, TestMachine.Resources), VectorArtLibrary.LoadOrDefault(TestMachine.Resources));
        hud.Stepper.Update(world, 1280, 720, 0.1f);
        world.WorldId = "underworld";

        for (int i = 0; i < 40; i++)
        {
            hud.Stepper.Update(world, 1280, 720, 0.1f);
        }

        hud.Climb.IsRunning.Should().BeTrue("nothing has drawn the film on");
        hud.Elements.DeepArrival.Widget.IsVisible.Should().BeFalse("a name behind the film is read by nobody");

        for (int i = 0; i < 40; i++)
        {
            hud.Climb.Step(0.1f, reduceMotion: false);
        }

        for (int i = 0; i < 25; i++)
        {
            hud.Stepper.Update(world, 1280, 720, 0.1f);
        }

        hud.Elements.DeepArrival.Widget.IsVisible.Should().BeTrue();
    }

    [Theory]
    [InlineData(1280, 720, 1f)]
    [InlineData(1600, 900, 1.25f)]
    [InlineData(1920, 1080, 1.5f)]
    [InlineData(2560, 1440, 2f)]
    [InlineData(2560, 1440, 1f)]
    [InlineData(1120, 630, null)]
    [InlineData(960, 540, null)]
    public void Update_NamingALandAtAnAscent_NeverMeetsThePromptOrTheNamePlate(int width, int height, float? scale)
    {
        // A plate from low on the screen to as high as the nearest camera puts it.
        foreach (float high in new[] { 0.16f, 0.22f, 0.28f })
        {
            StillWorld world = new(generator: new UnderworldWorldGenerator(new ProceduralWorldGenerator(1337UL)));
            using GL gl = HeadlessGl.Create();
            using GraphicsDevice device = new(gl);
            using HudOverlay hud = new(
                ShownWorldSession.Over(world), device, new HudStores(string.Empty, TestMachine.Resources), VectorArtLibrary.LoadOrDefault(TestMachine.Resources));
            hud.Surface.Resources.UiScale.Choice = scale;
            RectangleF hero = new((width * 0.5f) - 40f, height * 0.4f, 80f, height * 0.15f);
            RectangleF plate = new((width * 0.5f) - 60f, height * (0.5f - high), 120f, height * 0.05f);
            RectangleF ascent = new((width * 0.5f) - 48f, height * (0.5f - high), 96f, height * 0.2f);
            hud.State.HeroPlate = plate;
            hud.State.InteractPrompt = new InteractionPrompt(InteractionKind.ClimbAscent, ascent, hero) { HeroPlate = plate };
            int named = 0;

            for (int i = 0; i < 100; i++)
            {
                hud.Stepper.Update(world, width, height, 0.1f);
                BitmapFont font = hud.Surface.Resources.ActiveHudFontSet.Ui;
                int canvas = hud.Surface.Resources.UiScale.CanvasWidth;
                RectangleF name = hud.Elements.DeepArrival.Room(font, canvas);
                if (name.Width <= 0f)
                {
                    continue;
                }

                named++;
                RectangleF prompt = hud.Elements.Composition.MainHud.OfType<InteractPromptElement>().Single().Bounds(world, font);
                prompt.Width.Should().Be(0f, "the prompt waits for the name");
                float used = hud.Surface.Resources.UiScale.Scale;
                name.Bottom.Should().BeLessThanOrEqualTo(plate.Y / used, $"the plate stands {high} of the screen over the middle");
            }

            named.Should().BeGreaterThan(0, "the land is named");
            hud.Elements.Composition.MainHud.OfType<InteractPromptElement>().Single()
                .Bounds(world, hud.Surface.Resources.ActiveHudFontSet.Ui).Width.Should().BeGreaterThan(0f, "the prompt comes back");
        }
    }

    [Fact]
    public void Facing_OfThePortrait_LooksAsideAFewTimesInAnHourAndOnlyWhenAfraidAndAlone()
    {
        PlayerFrameWidget portrait = new();
        portrait.Step(Substitute.For<IWorldCombatView>(), PlayerFrameWidget.QuietSeconds + 1f);
        int Aside(float dread, bool still) => Enumerable.Range(0, 36_000)
            .Count(tenth => portrait.Facing(new UnderworldMood(1f, dread, tenth / 10f, still)) != Direction8.South);

        Aside(1f, still: false).Should().BeInRange(40, 60, "four looks of a little over a second");
        Aside(0.5f, still: false).Should().Be(0);
        Aside(1f, still: true).Should().Be(0);
    }

    [Fact]
    public void Root_OfTheUnexplored_CreepsByACellAndBackOnlyAtHighDread()
    {
        int[] Over(float dread, bool still) =>
            [.. Enumerable.Range(0, 70).Select(tenth => UnknownDark.Root(new UnderworldMood(1f, dread, tenth / 10f, still), 0u)).Distinct().Order()];

        Over(UnknownDark.CreepingDread, still: false).Should().HaveCount(3);
        Over(UnknownDark.CreepingDread, still: false).Should().BeInAscendingOrder().And.Contain(Over(UnknownDark.CreepingDread, still: true));
        Over(0.3f, still: false).Should().HaveCount(1);
        Over(1f, still: true).Should().HaveCount(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Draw_OfTheUnexploredAtFullDread_LeavesWhatWasExploredReadable(bool stillMotion)
    {
        using GL gl = FrameRecorder.Create();
        using GraphicsDevice device = new(gl);
        using SpriteBatch sprites = new(device);
        using HudOverlay hud = new(
            ShownWorldSession.Over(new StillWorld()), device, new HudStores(string.Empty, TestMachine.Resources), VectorArtLibrary.LoadOrDefault(TestMachine.Resources));
        hud.Stepper.Update(new StillWorld(), 1280, 720, 0.1f);
        int size = Carbon.Maps.Data.Chunk2D.Size;
        byte[] west = new byte[size * size * 4];
        for (int i = 0; i < size * size; i++)
        {
            west[(i * 4) + 3] = i % size < size / 2 ? (byte)255 : (byte)0;
        }

        UnknownDark dark = new(1);
        dark.Read(0, west);
        UnknownDark.Chunk chunk = new(0, 0, 0, -1, -1, -1, -1);
        WorldMapView view = new(size / 2f, size / 2f, size / 2f, new RectangleF(0f, 0f, 640f, 640f));
        RectangleF clip = new(-640f, -640f, 1920f, 1920f);
        float border = view.Project(size / 2f, 0f).X;
        float cell = UnknownDark.CellTiles * view.PixelsPerTile;

        for (float seconds = 0f; seconds < 14f; seconds += 0.4f)
        {
            hud.Surface.Resources.UiSkin.Mood = new UnderworldMood(1f, 1f, seconds, stillMotion);
            Dictionary<(float X, float Y, float U, float V), int> drawn = FrameRecorder.Corners(() =>
            {
                sprites.Begin(DepthSortMode.Immediate, transformMatrix: Carbon.Graphics.Batching.Camera.ScreenProjection.TopLeft(1280, 720));
                dark.Draw(sprites, hud.Surface.Resources.UiSkin, in chunk, in view, in clip);
                sprites.End();
            });

            // The chunk's own west edge is unexplored too: only what lies by the middle border is asked about.
            drawn.Keys.Should().NotContain(p => p.X > cell && p.X < border - cell && p.Y > cell && p.Y < 640f - cell,
                "a cell two cells into explored land keeps its colour");
            drawn.Keys.Should().Contain(p => p.X > border, "the roots grow out into the unexplored");
        }

        if (stillMotion)
        {
            Enumerable.Range(0, 400).Max(i => UnknownDark.Stir(new UnderworldMood(1f, 1f, 0f, true), i, 0))
                .Should().BeLessThanOrEqualTo(0.35f);
        }
    }

    [Fact]
    public void ActorRect_OfEveryMonsterAtItsHighestRank_HoldsTheWholeRig()
    {
        string[] rigs = Directory.GetFiles(Path.Combine(RepositoryPaths.Root, "resources", "art", "monsters"), "*.cvg.json");
        rigs.Should().NotBeEmpty();
        foreach (string path in rigs)
        {
            using JsonDocument art = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            float scale = art.RootElement.GetProperty("worldHeight").GetSingle() / art.RootElement.GetProperty("designHeight").GetSingle();
            float drawn = art.RootElement.GetProperty("worldHeight").GetSingle() * 1.24f;
            (float side, float up) = Reach(art.RootElement);

            RectangleF room = FramePainter.ActorRect(Vector2.Zero, 32f, drawn);

            room.Right.Should().BeGreaterThanOrEqualTo((side * scale * 1.24f) - 0.01f, path);
            (-room.Y).Should().BeGreaterThanOrEqualTo((up * scale * 1.24f) - 0.01f, path);
        }
    }

    // How far a rig's shapes lie to a side of its feet and above them, in design units.
    private static (float Side, float Up) Reach(JsonElement rig)
    {
        (float side, float up) = (0f, 0f);
        foreach (JsonElement shape in rig.GetProperty("shapes").EnumerateArray())
        {
            if (shape.TryGetProperty("points", out JsonElement points))
            {
                foreach (JsonElement point in points.EnumerateArray())
                {
                    (side, up) = (MathF.Max(side, MathF.Abs(point[0].GetSingle())), MathF.Max(up, -point[1].GetSingle()));
                }

                continue;
            }

            float x = Number(shape, "x");
            float y = Number(shape, "y");
            side = MathF.Max(side, MathF.Max(MathF.Abs(x) + Number(shape, "rx"), MathF.Max(MathF.Abs(x + Number(shape, "w")), MathF.Abs(Number(shape, "x2")))));
            up = MathF.Max(up, MathF.Max(Number(shape, "ry") - y, MathF.Max(-y, -Number(shape, "y2"))));
        }

        return (side, up);
    }

    private static float Number(JsonElement shape, string name) => shape.TryGetProperty(name, out JsonElement value) ? value.GetSingle() : 0f;

    private static ColorRgba Opaque(ColorRgba color) => new(color.R, color.G, color.B, 255);

    private static ColorRgba Over(ColorRgba glass, ColorRgba behind)
    {
        float a = glass.A / 255f;
        return new ColorRgba(
            (byte)MathF.Round((glass.R * a) + (behind.R * (1f - a))),
            (byte)MathF.Round((glass.G * a) + (behind.G * (1f - a))),
            (byte)MathF.Round((glass.B * a) + (behind.B * (1f - a))),
            255);
    }

    private void Pass(ChunkWorld2D? world, float dread, float seconds)
    {
        _terrain.TryGetChunkWorld().Returns(world);
        for (float passed = 0f; passed < seconds - (Step / 2f); passed += Step)
        {
            _sense.Step(_terrain, dread, Step, _display);
        }
    }
}
