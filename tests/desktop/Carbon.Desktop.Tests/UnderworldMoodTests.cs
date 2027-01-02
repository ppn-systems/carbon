// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Banners;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Minimap.Land;
using Carbon.App.Ui.Menu;
using Carbon.App.Ui.Skin;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The one mood of the underworld: when it is there, and that it never takes away from what the interface says.</summary>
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
    public void Step_DreadEndsInOneFrame_TheMoodLetsItGoSlowly()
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
            }
        }
    }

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
