// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Diagnostics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Diagnostics;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Settings.Diagnostics;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The debug panel: its lines, its place, how often it asks and what a frame of it costs.</summary>
[Collection("GameText")]
public sealed class DebugOverlayTests : IDisposable
{
    private static readonly DebugFacts s_facts = new(
        60, 18, new PingReading(PingState.Measured, 42, 44, 61, 2), "play.example.net:57206",
        new HeroPlace(12, -7, "biome.lush_plains"), 212, 48_630, "A card", GraphicsQuality.High, "1.2.3");

    private readonly ILocalizer _previous = GameText.Current;

    public DebugOverlayTests() => GameText.Current = EnglishText.Create();

    public void Dispose() => GameText.Current = _previous;

    [Fact]
    public void Take_AllFacts_SaysEachOnItsLine()
    {
        DebugPanelText text = new(new LogRing());

        text.Take(s_facts);

        _ = text.Facts.ToArray().Should().Equal(
            "60 fps · worst 18 ms",
            "Ping 42 · avg 44 · worst 61 · lost 2",
            "Server play.example.net:57206",
            "Tile 12, -7 · Lush Plains",
            "212 draws · 48,630 vertices",
            "A card",
            "Quality High · version 1.2.3");
    }

    [Fact]
    public void Take_OwnWorldOutsideAWorldAndNoNumber_SaysSoAndShowsNoOldNumber()
    {
        DebugPanelText text = new(new LogRing());
        text.Take(s_facts);

        text.Take(s_facts with { ServerAddress = null, Place = null, Ping = PingReading.Unknown });

        _ = text.Facts.ToArray().Should().Contain("Own world").And.NotContain(line => line.StartsWith("Tile", StringComparison.Ordinal));
        _ = text.Facts[1].Should().Be("Ping —");
    }

    [Fact]
    public void Take_ThreeLostPingsAfterAnAnswer_ShowsADashForNowAndKeepsTheRest()
    {
        DateTimeOffset at = DateTimeOffset.UnixEpoch;
        PingHistory history = new();
        history.Answered(at, 40);
        for (int i = 1; i <= 3; i++)
        {
            history.Lost(at.AddSeconds(2 * i));
        }

        DebugPanelText text = new(new LogRing());

        text.Take(s_facts with { Ping = history.Reading() });

        _ = text.Facts[1].Should().Be("Ping — · avg 40 · worst 40 · lost 3");
    }

    [Fact]
    public void Take_MoreThanEightLines_KeepsTheNewestWithTheirErrors()
    {
        LogRing ring = new();
        DateTimeOffset at = new(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);
        for (int i = 0; i < 12; i++)
        {
            ring.Take(new LogLine(at.AddSeconds(i), $"line {i}", IsError: i == 11));
        }

        DebugPanelText text = new(ring);

        text.Take(s_facts);

        _ = text.Log.Length.Should().Be(8);
        _ = text.Log[0].Should().Be(("09:00:04 line 4", false));
        _ = text.Log[7].Should().Be(("09:00:11 line 11", true));
    }

    [Theory]
    [InlineData(92f, 612f, 8)]
    [InlineData(440f, 612f, 2)]
    [InlineData(500f, 612f, 0)]
    public void Place_LittleRoom_GivesUpLinesOfTheLogAndStaysInside(float top, float bottom, int lines)
    {
        LogRing ring = new();
        for (int i = 0; i < 8; i++)
        {
            ring.Take(new LogLine(DateTimeOffset.UnixEpoch, "a line", IsError: false));
        }

        DebugPanelText text = new(ring);
        text.Take(s_facts);

        (RectangleF plate, int shown) = DebugPanelWidget.Place(15f, top, bottom, text);

        _ = shown.Should().Be(lines);
        _ = plate.Bottom.Should().BeLessThanOrEqualTo(bottom);
        if (lines > 0)
        {
            _ = plate.Y.Should().BeGreaterThanOrEqualTo(top);
        }
    }

    [Fact]
    public void Draw_SixtyFramesASecond_AsksAtMostFourTimesAndAllocatesNothing()
    {
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using SpriteBatch sprites = new(device);
        using HudOverlayRenderer hud = new(QuietWorld.Session(), device, new HudStores(string.Empty), VectorArtLibrary.LoadOrDefault());
        LogRing ring = new();
        ring.Take(new LogLine(DateTimeOffset.UnixEpoch, "a line", IsError: true));
        DisplaySettings display = new UiSettings().Display;
        int asked = 0;
        DebugOverlay overlay = new(display, new DebugPanelText(ring), _ =>
        {
            asked++;
            return s_facts;
        });
        DebugOverlayFrame frame = new(1d / 60d, 92f, 612f, InWorld: true, GraphicsQuality.High);
        Matrix4x4 projection = Matrix4x4.Identity;
        void Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                overlay.Draw(device, sprites, hud.Surface.Resources.UiSkin, hud.Surface.Resources.ActiveHudFontSet.Caption, in projection, in frame);
            }
        }

        Frames(60);
        _ = asked.Should().Be(0, "the panel is off until the player turns it on");

        display.ShowDebug = true;
        Frames(60);
        _ = asked.Should().BeInRange(3, 5);

        Frames(240);
        AllocationResult result = AllocationProbe.Measure(120, 10, _ => Frames(1));
        _ = result.Bytes.Should().Be(0L, result.ToString());
    }

    [Fact]
    public void Add_ASecondOfFrames_CountsThemAndKeepsTheLongest()
    {
        FramePace pace = new();
        for (int i = 0; i < 49; i++)
        {
            pace.Add(0.02);
        }

        _ = pace.Fps.Should().Be(0, "no whole second has passed");

        pace.Add(0.05);

        _ = pace.Fps.Should().Be(49);
        _ = pace.WorstMs.Should().Be(50);
    }

    [Fact]
    public void Take_TheSourceInAServerAndInItsOwnWorld_NamesTheServerOnlyThere()
    {
        using MenuFlow flow = new MenuFlowBuilder().Build();
        DebugFactsSource source = new(flow.Session, flow.Session, flow.Entrance.Target, flow.Stage);
        DebugSample sample = new(60, 17, 10, 100, InWorld: false, GraphicsQuality.High);

        DebugFacts server = source.Take(sample);
        flow.Entrance.Target.PlayLocally(new LocalWorldEntry("w", "World", 1UL, default, default, "w", "w.db"));
        DebugFacts own = source.Take(sample);

        _ = server.ServerAddress.Should().Be("127.0.0.1:7777");
        _ = server.Place.Should().BeNull();
        _ = own.ServerAddress.Should().BeNull();
    }
}
