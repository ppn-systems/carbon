// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.Economy.Repair;
using Carbon.Desktop.Hud.Economy.Stations;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Input;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Containers;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The switch leads from one window of a station to the next and keeps the chosen item.</summary>
public sealed class StationScreenSwitcherTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const int BowSlot = 1;

    private readonly SubstituteWorldSession _world = new();
    private readonly SyncedItemCatalog _items = new();
    private readonly HudUiState _state = new();
    private readonly UiScaleState _ui = new(() => null);
    private readonly HudOverlayRenderer _hud;
    private readonly uint _bow;

    public StationScreenSwitcherTests()
    {
        _world.Inner.Items.Returns(_items);
        _world.Inner.LocalPlayerGold.Returns(1_000_000L);
        _world.Inner.IsNearForgeStation(Arg.Any<float>()).Returns(true);
        _world.Inner.GetRepairStationTier(Arg.Any<RepairVenue>()).Returns(9);
        _bow = _items.Rules.ItemCatalog.ResolveId("hunting_bow");
        _world.Inventory[0] = new ItemSlot(_items.Rules.ItemCatalog.ResolveId("iron_sword"), 1, InstanceId: 1UL, Durability: 20f);
        _world.Inventory[BowSlot] = new ItemSlot(_bow, 1, InstanceId: 2UL, Durability: 20f);
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), _state, _ui, PlayerFiles.InMemory());
    }

    public void Dispose()
    {
        _hud.Dispose();
        _ui.Dispose();
        ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    // Starts at repair, so that neither other window has held the bow before the switch hands it over.
    [Fact]
    public void Press_FromRepair_OpensTheForgeAndCraftingOnTheSameItem()
    {
        _hud.RepairWindow.OpenBest(_world);
        _hud.RepairWindow.State.Choose(_world, _bow);

        this.Press(RepairWindowRect(), StationScreen.Enhance);

        _hud.ForgeWindow.IsOpen.Should().BeTrue();
        _hud.RepairWindow.IsOpen.Should().BeFalse();
        _hud.ForgeWindow.ResolveTargetSlot(_world).Should().Be(BowSlot);

        this.Press(ForgeWindowRect(), StationScreen.Craft);

        _hud.ForgeWindow.IsOpen.Should().BeFalse();
        _hud.CraftingTab.ChosenItem(_world).Should().Be(_bow);

        this.Press(CraftingWindowRect(), StationScreen.Repair);

        _hud.RepairWindow.IsOpen.Should().BeTrue();
        _hud.RepairWindow.State.SelectedSlot.Should().Be(BowSlot);
    }

    [Fact]
    public void Press_OnAVenueChip_MovesRepairThere()
    {
        _hud.RepairWindow.OpenBest(_world);
        _hud.RepairWindow.State.Venue.Should().Be(RepairVenue.Station);
        (float ox, float oy) = RepairLayout.Origin(Width, Height);

        this.Click(RepairVenueTabs.Rect(ox, oy, RepairVenue.Blacksmith));

        _hud.RepairWindow.State.Venue.Should().Be(RepairVenue.Blacksmith);
    }

    private static RectangleF ForgeWindowRect()
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        return ForgeAnvilLayout.GetWindowRect(ox, oy);
    }

    private static RectangleF RepairWindowRect()
    {
        (float ox, float oy) = RepairLayout.Origin(Width, Height);
        return RepairLayout.Window(ox, oy);
    }

    private static RectangleF CraftingWindowRect()
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(Width, Height);
        return PlayerModalTabs.WindowRect(in layout);
    }

    private void Press(RectangleF window, StationScreen screen) => this.Click(StationSwitchLayout.Button(in window, (int)screen, 3));

    private void Click(RectangleF button)
    {
        Vector2 at = new(button.X + (button.Width * 0.5f), button.Y + (button.Height * 0.5f));
        DesktopInputFrame click = new(
            MoveDirection: Vector2.Zero, Sprint: false, ZoomMultiplier: null, JumpPressed: false, LeftClickPressed: true, LeftMouseDown: true,
            RightClickPressed: false, RightMouseDown: false, ShiftHeld: false, ScrollSlotDelta: 0, MouseScreenPosition: at, NumberSlotPressed: null,
            SkillSlotPressed: null, ToggleInventoryPressed: false, CycleTargetPressed: false, InteractOrPickupPressed: false, DropItemPressed: false,
            ToggleCraftPressed: false, ToggleForgePressed: false, ToggleMinimapPressed: false, ToggleRestPressed: false, ToggleHudPressed: false,
            HarvestPressed: false, ToggleDoorPressed: false, DemolishStructurePressed: false, ToggleDebugPressed: false, ScreenshotPressed: false,
            EscapePressed: false);
        _hud.Input.DeliverInput(_world, WindowFrames.Of(click, Width, Height));
    }
}
