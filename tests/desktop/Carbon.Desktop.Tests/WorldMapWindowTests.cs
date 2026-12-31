// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The world map: the wheel, the legend, the side panel, the delete question and the pin name.</summary>
public sealed class WorldMapWindowTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly MultiplayerSession _world = new(new ServerOptions(), new PathOptions());
    private readonly HudUiState _state = new();
    private readonly UiScaleState _ui = new(() => null);
    private readonly ManualClock _clock = new();
    private readonly HudOverlayRenderer _hud;
    private readonly WorldMapModalWidget _widget;

    public WorldMapWindowTests()
    {
        _hud = new HudOverlayRenderer(_world, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, PlayerFiles.InMemory()), Substitute.For<IVectorArtLibrary>(), _state, _ui);
        _widget = WorldMaps.Widget(Substitute.For<IGraphicsDevice>(), _world, _clock);
        _world.ReplicatedWorld.ChunkWorld = new ChunkWorld2D(new ProceduralWorldGenerator(9001UL), 32);
        _hud.Input.OpenWorldMapModal();
    }

    private ExploredMap Explored => _hud.Map.Exploration.Map;

    private WorldMapUiState Map => _hud.WorldMapWindow.Map;

    private static WorldMapLayout Layout => WorldMapLayout.Compute(Width, Height);

    public void Dispose()
    {
        _widget.Dispose();
        _hud.Dispose();
        _ui.Dispose();
        _world.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void TheWheelOverTheMap_Zooms()
    {
        float opened = this.Map.Camera.Radius;

        this.Wheel(1, Layout.MapViewport.Center).Should().BeTrue();
        float far = this.Map.Camera.Radius;
        this.Wheel(-1, Layout.MapViewport.Center).Should().BeTrue();

        far.Should().BeGreaterThan(opened, "a turn toward the player steps back from the map");
        this.Map.Camera.Radius.Should().BeLessThan(far);
    }

    [Fact]
    public void TheWheelOverThePinList_ShowsLaterAndEarlierRowsAndStopsAtBothEnds()
    {
        for (int i = 0; i < MapPinEntry.MaxPerMap; i++)
        {
            _ = this.Explored.Pins.Add(i, i, MapPinIconKind.Target, $"Pin {i}");
        }

        Vector2 over = this.Panel().List.Bounds.Center;

        _ = this.Wheel(-1, over);
        this.Map.PinList.First.Should().Be(0, "the list starts at its first row");
        _ = this.Wheel(1, over);
        this.Map.PinList.First.Should().Be(1);
        _ = this.Wheel(1000, over);
        this.Map.PinList.First.Should().Be(this.Map.PinList.Max).And.BeGreaterThan(1);
        _ = this.Wheel(-1, over);
        this.Map.PinList.First.Should().Be(this.Map.PinList.Max - 1);
    }

    [Fact]
    public void TheMap_OpensWithoutItsLegendAndWithoutASidePanelForNothing()
    {
        this.Map.ShowLegend = true;
        _hud.Input.OpenWorldMapModal();

        this.Map.ShowLegend.Should().BeFalse();
        this.Panel().Bounds.Height.Should().Be(0f, "there is no pin, no death and nothing chosen");

        _ = this.Explored.Pins.Add(3f, 3f, MapPinIconKind.Home, "Camp");

        this.Panel().Bounds.Height.Should().BeInRange(1f, 120f, "one saved pin needs one row, not a full column");
    }

    [Fact]
    public void DeletingAPin_AsksFirstFromTheInspectorAndFromTheRow()
    {
        MapPinEntry first = this.Explored.Pins.Add(3f, 3f, MapPinIconKind.Home, "Camp")!;
        MapPinEntry second = this.Explored.Pins.Add(5f, 5f, MapPinIconKind.Home, "Mine")!;
        this.Map.SelectPin(first);
        Vector2 button = this.Panel().DeleteButton.Center;

        this.Click(button);
        this.Click(button);
        this.Explored.Pins.All.Should().HaveCount(2, "a double-click does not confirm");
        _clock.Advance(TimeSpan.FromSeconds(1));
        this.Click(button);
        this.Explored.Pins.Find(first.Id).Should().BeNull();

        this.Panel().List.TryGetRect(0, out RectangleF row).Should().BeTrue();
        Vector2 cross = WorldMapSidePanel.RowDelete(in row).Center;
        this.Click(cross);
        this.Explored.Pins.Find(second.Id).Should().NotBeNull();
        _clock.Advance(TimeSpan.FromSeconds(1));
        this.Click(cross);
        this.Explored.Pins.All.Should().BeEmpty();
    }

    [Theory]
    [InlineData(9002UL, "Aria")]
    [InlineData(9001UL, "Bram")]
    public void AChoice_BelongsToItsMap_AndAnotherMapsPinKeepsItsName(ulong seed, string character)
    {
        this.Explored.BindWorld(9001UL, "Aria");
        MapPinEntry camp = this.Explored.Pins.Add(3f, 3f, MapPinIconKind.Home, "Camp")!;
        this.Map.SelectPin(camp, focusNameEditor: true);
        _ = this.Map.PinName.AppendChar('!');

        this.Explored.BindWorld(seed, character);
        MapPinEntry other = this.Explored.Pins.Add(5f, 5f, MapPinIconKind.Home, "Mine")!;
        other.Id.Should().Be(camp.Id, "numbers start over on every map");

        this.Map.SelectedPinId.Should().Be(0L);
        this.Map.PinName.Text.Should().BeEmpty();
        this.Map.IsEditingPinName.Should().BeFalse();
        _hud.WorldMapWindow.ConfirmWorldMapPinName();
        other.Name.Should().Be("Mine");
    }

    [Fact]
    public void ANameBoxThatWasOnlyFilled_WritesNothing()
    {
        MapPinEntry pin = this.Explored.Pins.Add(3f, 3f, MapPinIconKind.Home, "Camp")!;
        this.Map.SelectPin(pin, focusNameEditor: true);
        _ = this.Explored.Pins.Rename(pin.Id, "Harbour");

        _hud.WorldMapWindow.ConfirmWorldMapPinName();

        pin.Name.Should().Be("Harbour");
    }

    [Fact]
    public void ForgettingTheDeathMarker_AsksFirst()
    {
        this.Explored.Way.RecordDeath(new Vector2(64f, 64f), 16f);
        this.Map.SelectedDeathMarker = true;
        Vector2 button = this.Panel().DeleteButton.Center;

        this.Click(button);
        this.Explored.Way.LastDeathTile.Should().NotBeNull();
        _clock.Advance(TimeSpan.FromSeconds(1));
        this.Click(button);

        this.Explored.Way.LastDeathTile.Should().BeNull();
    }

    // Telex: each replacement is backspaces then the new letters, as the input methods send it.
    [Fact]
    public void ThePinName_TakesVietnameseLettersAndShowsThemOnTheMap()
    {
        MapPinEntry pin = this.Explored.Pins.Add(3f, 3f, MapPinIconKind.Home, "Camp")!;
        this.Map.SelectPin(pin, focusNameEditor: true, startBlankDraft: true);
        TextFieldBuffer field = _hud.WorldMapWindow.Map.PinName;

        foreach (char letter in "d\bđuo\b\bươ\b\bường")
        {
            if (letter == '\b')
            {
                field.Backspace();
            }
            else
            {
                field.AppendChar(letter);
            }
        }

        field.Text.Should().Be("đường");
        this.Explored.Pins.Find(pin.Id)!.Name.Should().Be("đường");
    }

    private WorldMapSidePanel Panel()
    {
        WorldMapLayout layout = Layout;
        return WorldMapSidePanel.For(in layout, this.Explored.Pins, this.Explored.Way, this.Map);
    }

    private bool Wheel(int notches, Vector2 mouse)
    {
        HudWindowInput at = new(mouse, Width, Height);
        return _hud.Input.DeliverWheel(in at, notches);
    }

    private void Click(Vector2 at) =>
        _widget.HandleInput(at, leftClickPressed: true, leftMouseDown: false, rightClickPressed: false, this.Map, this.Explored.Pins, this.Explored.Way, _world, Width, Height);
}
