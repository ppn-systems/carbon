// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Hud.Status.Targeting;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.ScreenshotTool;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The HUD's window rules (audit OOP-3): which window is open, which tab shows, what opening one closes, and what the
/// carried slot and minimap wheel do around them.
/// </summary>
public sealed class HudUiStateRulesTests : IDisposable
{
    private const int ViewportWidth = 1280;

    private readonly HudUiState _state = new();
    private readonly HudOverlayRenderer _hud;
    private readonly IWorldSession _world = QuietWorld.For<IWorldSession>();

    public HudUiStateRulesTests() => _hud = new HudOverlayRenderer(_world, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), _state);

    [Fact]
    public void NewHud_StartsVisibleWithNoWindowOpen()
    {
        _state.IsVisible.Should().BeTrue();
        _hud.State.Windows.HasOpen.Should().BeFalse();
        _hud.PlayerWindow.IsOpen.Should().BeFalse();
        _hud.PlayerWindow.ActiveTab.Should().Be(PlayerModalTab.Inventory);
        _hud.TradeWindow.DragSlot.Should().Be(-1);
        _hud.InventoryTab.CarriedSlot.Should().Be(-1);
    }

    [Fact]
    public void OpenOrTogglePlayerTab_FromOtherWindows_OpensTheTabAndClosesForgeSettingsTraderAndRepair()
    {
        _hud.TradeWindow.Show(Trader());
        _hud.State.Windows.Open(_hud.SettingsWindow);

        _hud.PlayerWindow.OpenOrToggle(PlayerModalTab.Crafting).Should().BeTrue();

        _hud.PlayerWindow.IsOpen.Should().BeTrue();
        _hud.PlayerWindow.ActiveTab.Should().Be(PlayerModalTab.Crafting);
        _hud.SettingsWindow.IsOpen.Should().BeFalse();
        _hud.TradeWindow.Content.Should().BeNull();
    }

    [Fact]
    public void OpenOrTogglePlayerTab_TheShownTab_ClosesTheWindowAndDropsTheCarriedSlot()
    {
        _hud.PlayerWindow.OpenOrToggle(PlayerModalTab.Inventory);
        _hud.InventoryTab.CarriedSlot = 7;

        _hud.PlayerWindow.OpenOrToggle(PlayerModalTab.Inventory).Should().BeTrue();

        _hud.PlayerWindow.IsOpen.Should().BeFalse();
        _hud.InventoryTab.CarriedSlot.Should().Be(-1);
        _hud.State.Windows.HasOpen.Should().BeFalse();
    }

    [Theory]
    [InlineData(PlayerModalTab.Character, -1)]
    [InlineData(PlayerModalTab.Crafting, -1)]
    public void OpenOrTogglePlayerTab_SwitchingAwayFromInventory_DropsTheCarriedSlot(PlayerModalTab tab, int expectedCarried)
    {
        _hud.PlayerWindow.OpenOrToggle(PlayerModalTab.Inventory);
        _hud.InventoryTab.CarriedSlot = 7;

        _hud.PlayerWindow.OpenOrToggle(tab);

        _hud.PlayerWindow.ActiveTab.Should().Be(tab);
        _hud.InventoryTab.CarriedSlot.Should().Be(expectedCarried);
    }

    [Fact]
    public void OpenOrTogglePlayerTab_SwitchingToInventory_KeepsTheCarriedSlot()
    {
        _hud.PlayerWindow.OpenOrToggle(PlayerModalTab.Character);
        _hud.InventoryTab.CarriedSlot = 7;

        _hud.PlayerWindow.OpenOrToggle(PlayerModalTab.Inventory);

        _hud.PlayerWindow.ActiveTab.Should().Be(PlayerModalTab.Inventory);
        _hud.InventoryTab.CarriedSlot.Should().Be(7);
    }

    [Fact]
    public void OpenOrTogglePlayerTab_SkillsWithoutRaceSkills_IsRefusedAndChangesNothing()
    {
        _world.Growth.RaceId.Returns((ushort)99);
        _hud.State.Windows.Open(_hud.ForgeWindow);

        _hud.PlayerWindow.OpenOrToggle(PlayerModalTab.Skills).Should().BeFalse();

        _hud.PlayerWindow.IsOpen.Should().BeFalse();
        _hud.ForgeWindow.IsOpen.Should().BeTrue("a refused tab closes nothing");
    }

    [Fact]
    public void OpenOrTogglePlayerTab_SkillsWithRaceSkills_Opens()
    {
        _world.Growth.RaceId.Returns((ushort)1);

        _hud.PlayerWindow.OpenOrToggle(PlayerModalTab.Skills).Should().BeTrue();

        _hud.PlayerWindow.IsOpen.Should().BeTrue();
        _hud.PlayerWindow.ActiveTab.Should().Be(PlayerModalTab.Skills);
    }

    [Fact]
    public void CloseAll_ClosesSettingsAndTheWindowUnderIt()
    {
        _hud.PlayerWindow.OpenOrToggle(PlayerModalTab.Inventory);
        _hud.InventoryTab.CarriedSlot = 3;
        _hud.State.Windows.Open(_hud.SettingsWindow);

        _hud.State.Windows.CloseAll();

        _hud.State.Windows.HasOpen.Should().BeFalse();
        _hud.PlayerWindow.IsOpen.Should().BeFalse();
        _hud.SettingsWindow.IsOpen.Should().BeFalse();
        _hud.InventoryTab.CarriedSlot.Should().Be(-1);
    }

    [Fact]
    public void OpenSettings_ClosesTheOtherWindowsAndOpensSettings()
    {
        _hud.PlayerWindow.OpenOrToggle(PlayerModalTab.Character);
        _hud.TradeWindow.Show(Trader());

        _hud.OpenSettings(SettingsPage.Controls);

        _hud.SettingsWindow.IsOpen.Should().BeTrue();
        _hud.PlayerWindow.IsOpen.Should().BeFalse();
        _hud.TradeWindow.Content.Should().BeNull();
        _hud.SettingsWindow.Widget.CurrentPage.Should().Be(SettingsPage.Controls);
    }

    [Theory]
    [InlineData("controls", SettingsPage.Controls)]
    [InlineData("settings", SettingsPage.Menu)]
    public void CaptureModalOpener_SettingsModals_OpenExpectedSettingsPage(string modal, SettingsPage expectedPage)
    {
        CaptureModalOpener.Open(_hud, _world, modal, ToolWords.Read(static _ => null), modsDirectory: null);

        _hud.SettingsWindow.IsOpen.Should().BeTrue();
        _hud.SettingsWindow.Widget.CurrentPage.Should().Be(expectedPage);
    }

    [Fact]
    public void CaptureModalOpener_Build_OpensTheBuildPaletteOnly()
    {
        CaptureModalOpener.Open(_hud, _world, "build", ToolWords.Read(static _ => null), modsDirectory: null);

        _state.BuildPalette.IsOpen.Should().BeTrue("the build palette capture needs the palette docked");
        _hud.SettingsWindow.IsOpen.Should().BeFalse();
    }

    [Theory]
    [InlineData("player")]
    [InlineData("forge")]
    [InlineData("settings")]
    [InlineData("trader")]
    [InlineData("repair")]
    public void HasActiveModal_AnyWindowOpen_IsTrue(string window)
    {
        switch (window)
        {
            case "player":
                _hud.State.Windows.Open(_hud.PlayerWindow);
                break;
            case "forge":
                _hud.State.Windows.Open(_hud.ForgeWindow);
                break;
            case "settings":
                _hud.State.Windows.Open(_hud.SettingsWindow);
                break;
            case "trader":
                _hud.TradeWindow.Show(Trader());
                break;
            default:
                _hud.RepairWindow.Open(RepairVenue.Blacksmith);
                break;
        }

        _hud.State.Windows.HasOpen.Should().BeTrue();
    }

    [Fact]
    public void HasActiveModal_InteractPrompt_IsNotAWindow()
    {
        _state.InteractPrompt = default(InteractionPrompt);

        _hud.State.Windows.HasOpen.Should().BeFalse();
    }

    [Fact]
    public void TryZoomMinimap_OverTheMap_ZoomsOnlyWhenVisibleShownAndNoWindowIsOpen()
    {
        Vector2 overMap = PointOverMinimap();
        _hud.Settings.Display.ShowMinimap = true;
        _hud.Elements.Minimap.TryZoomMinimap(overMap, 1, ViewportWidth).Should().BeTrue();

        _hud.State.Windows.Open(_hud.ForgeWindow);
        _hud.Elements.Minimap.TryZoomMinimap(overMap, 1, ViewportWidth).Should().BeFalse("a window takes the wheel");
        _hud.State.Windows.Close(_hud.ForgeWindow);

        _state.IsVisible = false;
        _hud.Elements.Minimap.TryZoomMinimap(overMap, 1, ViewportWidth).Should().BeFalse("a hidden HUD takes nothing");
        _state.IsVisible = true;

        _hud.Settings.Display.ShowMinimap = false;
        _hud.Elements.Minimap.TryZoomMinimap(overMap, 1, ViewportWidth).Should().BeFalse("a hidden minimap takes nothing");
    }

    public void Dispose()
    {
        _hud.Dispose();
        _world.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    private static Vector2 PointOverMinimap()
    {
        for (int y = 0; y < 400; y += 4)
        {
            for (int x = ViewportWidth - 1; x > ViewportWidth - 400; x -= 4)
            {
                if (MinimapRadarWidget.ContainsPoint(new Vector2(x, y), ViewportWidth))
                {
                    return new Vector2(x, y);
                }
            }
        }

        throw new InvalidOperationException("No minimap point found.");
    }

    private static TraderView Trader() => new(1UL, Carbon.Contracts.Items.Traders.TraderKind.None, 0L, DateTimeOffset.UnixEpoch, [], [], CanRepair: false);
}
