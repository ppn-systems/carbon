// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Elements.Bars;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Hud.Settings.Diagnostics;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Menu.Server;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The ping line, its place and its two switches in the options.</summary>
[Collection("GameText")]
public sealed class PingLineTests : IDisposable
{
    private static readonly PingReading s_measured = new(PingState.Measured, 42, 44, 61, 0);

    private readonly ILocalizer _previous = GameText.Current;
    private readonly string _folder = Directory.CreateTempSubdirectory("carbon-ping-line-").FullName;

    public PingLineTests() => GameText.Current = EnglishText.Create();

    public void Dispose()
    {
        GameText.Current = _previous;
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData(59, 4)]
    [InlineData(60, 3)]
    [InlineData(119, 3)]
    [InlineData(120, 2)]
    [InlineData(249, 2)]
    [InlineData(250, 1)]
    public void QualityOf_AtTheBorders_LightsTheBarsOfTheServerList(int milliseconds, int bars)
    {
        PingReading reading = new(PingState.Measured, milliseconds, milliseconds, milliseconds, 0);

        _ = ConnectionSteps.Bars(PingChip.QualityOf(in reading)).Should().Be(bars);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void TextOf_BothLanguages_FitsBesideTheBars(string language)
    {
        Localizer localizer = EnglishText.Create();
        _ = localizer.SetLanguage(language);
        GameText.Current = localizer;
        PingChip chip = new();

        _ = chip.TextOf(s_measured).Should().Be("42 ms");
        _ = chip.TextOf(PingReading.Unknown).Should().Be("—");
    }

    [Theory]
    [InlineData(true, PingState.Measured, false, true)]
    [InlineData(true, PingState.Unknown, false, true)]
    [InlineData(false, PingState.Measured, false, false)]
    [InlineData(true, PingState.None, false, false)]
    [InlineData(true, PingState.Measured, true, false)]
    public void DrawText_SwitchLinkAndOwnWorld_DecideWhetherTheLineShows(bool wanted, PingState state, bool ownWorld, bool shown)
    {
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using SpriteBatch sprites = new(device);
        using HudOverlayRenderer hud = new(QuietWorld.Session(), device, new HudStores(string.Empty), VectorArtLibrary.LoadOrDefault());
        hud.Settings.Display.ShowPing = wanted;
        hud.State.IsOwnWorld = ownWorld;
        StillWorld world = new() { Ping = new PingReading(state, 42, 42, 42, 0) };
        hud.Surface.Link = world;
        PingLineElement line = new(hud.Surface);
        HudFrame frame = new(
            world, hud.Surface.Resources.ActiveHudFontSet, hud.Surface.Resources.GeometryBatch, hud.Surface.Resources.UiSkin,
            null, 0f, 1280, 720, null, null);

        sprites.Begin();
        line.DrawText(sprites, in frame);
        int drawn = BatchContents.SpriteCount(sprites);
        sprites.End();

        _ = (drawn > 0).Should().Be(shown);
    }

    [Fact]
    public void Rect_At1280By720_IsInTheMiddleOfTheTopEdgeAboveTheTopCards()
    {
        RectangleF line = PingLinePlace.Rect(1280);
        HudTopStack stack = new();

        stack.Arrange(new TopCards(default, default, default, new TopCard(320f, 40f), default, default, default, default, default, default), 400f, 720, 0f, PingLinePlace.Foot);

        _ = (line.X + (line.Width * 0.5f)).Should().Be(640f);
        _ = stack.Target.Should().BeGreaterThan(line.Bottom);
    }

    [Fact]
    public void DisplaySettings_NewSwitches_DefaultToPingOnAndDebugOffAndSurviveTheFile()
    {
        string path = Path.Combine(_folder, "settings.ini");
        _ = new UiSettings().Display.ShowPing.Should().BeTrue();
        _ = new UiSettings().Display.ShowDebug.Should().BeFalse();

        SettingsFiles.Write(path, settings =>
        {
            settings.Display.ShowPing = false;
            settings.Display.ShowDebug = true;
        });

        UiSettings read = SettingsFiles.Load(path);
        _ = read.Display.ShowPing.Should().BeFalse();
        _ = read.Display.ShowDebug.Should().BeTrue();
        _ = File.ReadAllText(path).Should().Contain("show_ping").And.Contain("show_debug");
    }

    [Fact]
    public void HandleClick_TheNewRows_ToggleTheSwitchesAndOpenTheLogFolder()
    {
        string path = Path.Combine(_folder, "settings.ini");
        SettingsModalWidget widget = new(new UiSettingsStore(path));
        widget.SelectTab(SettingsPage.Options);
        int opened = 0;
        SettingsModalContext context = new(OpenLogFolder: () => opened++);
        (float ox, float oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Options, 1280, 720);

        for (int index = 15; index <= 17; index++)
        {
            RectangleF row = SettingsModalLayout.GetDisplayOptionRect(ox, oy, index);
            _ = widget.HandleClick(new Vector2(row.X + 4f, row.Y + 4f), 1280, 720, context);
        }

        UiSettings read = SettingsFiles.Load(path);
        _ = read.Display.ShowPing.Should().BeFalse();
        _ = read.Display.ShowDebug.Should().BeTrue();
        _ = opened.Should().Be(1);
    }

    [Theory]
    [InlineData(false, 18)]
    [InlineData(true, 21)]
    public void Frame_OptionsPageAt1280By720_HoldsEveryRowAboveDone(bool ownWorld, int lastRow)
    {
        (float ox, float oy, float width, float height) = SettingsModalLayout.Frame(SettingsPage.Options, 1280, 720, ownWorld);

        RectangleF last = SettingsModalLayout.GetDisplayOptionRect(ox, oy, lastRow);
        RectangleF done = SettingsModalLayout.GetDoneButtonRect(ox, oy, width, SettingsPage.Options, ownWorld);

        _ = last.Bottom.Should().BeLessThanOrEqualTo(done.Y);
        _ = height.Should().BeLessThanOrEqualTo(540f, "the smallest remembered window is 960 by 540");
    }
}
