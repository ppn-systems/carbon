// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Minimap.Travel;
using Carbon.App.Networking.Session;
using Carbon.App.Networking.World.Lifecycle;
using Carbon.App.Ui.Fonts;
using Carbon.App.VectorArt;
using Carbon.Contracts.Maps.Travel;
using Carbon.Contracts.Maps.Travel.S2C;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The wheel turns the pages of the waystone window.</summary>
public sealed class WaystoneWindowTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly MultiplayerSession _world = new(new ServerOptions(), TestMachine.Paths());
    private readonly HudUiState _state = new();
    private readonly UiScaleState _ui = new(() => null);
    private readonly HudOverlayRenderer _hud;

    public WaystoneWindowTests() =>
        _hud = new HudOverlayRenderer(_world, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources, PlayerFiles.InMemory()), Substitute.For<IVectorArtLibrary>(), _state, _ui);

    public void Dispose()
    {
        _hud.Dispose();
        _ui.Dispose();
        _world.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Theory]
    [InlineData(WaystoneDestinationKind.HomeBed, "overworld", "HomeBed")]
    [InlineData(WaystoneDestinationKind.HomeBed, "caverns", "HomeBed")]
    [InlineData(WaystoneDestinationKind.Skyhaven, "skyhaven", "Village")]
    [InlineData(WaystoneDestinationKind.Waystone, "overworld", "Waystone")]
    [InlineData(WaystoneDestinationKind.Waystone, "caverns", "CaveEntrance")]
    public void TheSignOfADestination_IsTheMapsMarkOfThatPlace(WaystoneDestinationKind kind, string worldId, string mark) =>
        WaystoneDestinationSigns.SignOf(kind, worldId).ToString().Should().Be(mark);

    [Fact]
    public void TheWheel_ShowsLaterAndEarlierPagesAndStopsAtBothEnds()
    {
        _hud.WaystoneWindow.Show("overworld", 12, 12);
        using (ListWaystonesReply list = WaystoneSample.List((WaystoneWindowLayout.Rows * 2) + 1))
        {
            _world.Feature<TravelSession>().OnListWaystonesReply(list);
        }

        Vector2 over = WaystoneWindowLayout.Panel(Width, Height).Center;

        this.Wheel(-1, over);
        _hud.WaystoneWindow.Page.Should().Be(0);
        this.Wheel(1, over);
        _hud.WaystoneWindow.Page.Should().Be(1);
        this.Wheel(1, over);
        this.Wheel(1, over);
        _hud.WaystoneWindow.Page.Should().Be(2, "there are three pages");
        this.Wheel(-1, over);
        _hud.WaystoneWindow.Page.Should().Be(1);
    }

    private void Wheel(int notches, Vector2 mouse)
    {
        HudWindowInput at = new(mouse, Width, Height);
        _ = _hud.Input.DeliverWheel(in at, notches);
    }
}
