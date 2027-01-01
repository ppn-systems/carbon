// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.Session;
using Carbon.App.Hud.Build;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Settings;
using Carbon.App.VectorArt;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Layout rules of the HUD pieces restyled by prompt 58: the build palette, chat and the in-world pause frame.</summary>
public sealed class NightGlassHudTests
{
    [Fact]
    public void BuildPalette_HidesUnderAWindowOrWhileTyping()
    {
        HudUiState state = new();
        state.BuildPalette.Toggle();
        state.IsBuildPaletteShown.Should().BeTrue();

        state.Chat.BeginTyping();
        state.IsBuildPaletteShown.Should().BeFalse("the chat line takes the palette's place");
        state.Chat.InputLine.Cancel();

        using HudOverlayRenderer hud = new(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>(), state);
        hud.State.Windows.Open(hud.ForgeWindow);
        state.IsBuildPaletteShown.Should().BeFalse("a window covers it");
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void BuildPalette_HoldsAllEightCards(int width, int height)
    {
        RectangleF panel = BuildPaletteWidget.ComputePanelBounds(width, height);

        BuildPaletteLayout.CardsPerPage(in panel).Should().Be(8);
        BuildPaletteLayout.GetCardRect(in panel, 7).Right.Should().BeLessThanOrEqualTo(panel.Right);
    }

    [Theory]
    [InlineData(SettingsPage.Menu)]
    [InlineData(SettingsPage.Options)]
    [InlineData(SettingsPage.Controls)]
    public void PauseFrame_CloseCrossSitsInsideTheFrame(SettingsPage page)
    {
        (float ox, float oy, float width, float height) = SettingsModalLayout.Frame(page, 1280, 720);
        HudUiState state = new();
        using HudOverlayRenderer hud = new(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>(), state);
        hud.OpenSettings(page);
        IWorldSession session = QuietWorld.For<IWorldSession>();

        hud.Input.MoveFocus(session.Death, backwards: true, 1280, 720);
        hud.Input.TryGetFocusPoint(session.Death, 1280, 720, out Vector2 cross).Should().BeTrue();

        new RectangleF(ox, oy, width, height).Contains(cross).Should().BeTrue("the last control is the close cross");
        cross.X.Should().BeGreaterThan(ox + width - 48f);
        cross.Y.Should().BeLessThan(oy + 48f);
    }
}
