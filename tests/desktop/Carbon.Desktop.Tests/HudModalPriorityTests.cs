// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Tests.Fakes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Tests;

/// <summary>
/// One window is open at a time: the one opened later takes the place of the earlier one, and Settings stands above the other.
/// Every ordered pair says which window is drawn, takes the clicks and closes. The names are listed in the order of drawing.
/// </summary>
public sealed class HudModalPriorityTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const string Settings = nameof(SettingsWindow);

    private static readonly string[] s_windows =
    [
        Settings, nameof(PlayerWindow), nameof(SkillMasterWindow), nameof(LuckyWheelWindow), nameof(TowerWindow), nameof(FestivalWindow),
        nameof(QuestWindow), nameof(RiftWindow), nameof(WaystoneWindow), nameof(TradeWindow), nameof(RepairWindow), nameof(FurnaceWindow),
        nameof(ChestWindow), nameof(GuildVaultWindow), nameof(AuctionWindow), nameof(MailWindow), nameof(PlayerTradeWindow),
        nameof(ForgeWindow), nameof(SocialWindow), nameof(BountyBoardWindow), nameof(CodexWindow), nameof(PetsWindow), nameof(WorldMapWindow),
    ];

    // The windows the scene gives no input of its own: the click goes to the window.
    private static readonly string[] s_pointerOnly =
    [
        nameof(SkillMasterWindow), nameof(LuckyWheelWindow), nameof(RiftWindow), nameof(WaystoneWindow), nameof(TowerWindow),
        nameof(PetsWindow), nameof(QuestWindow), nameof(FestivalWindow), nameof(CodexWindow),
    ];

    private readonly HudOverlayRenderer _hud = Renderer();
    private readonly IWorldReadModel _world = QuietWorld.For<IWorldReadModel>();

    private HudWindowRegistry Windows => _hud.State.Windows;

    public void Dispose() => _hud.Dispose();

    public static TheoryData<string> Names() => [.. s_windows];

    public static TheoryData<string, string> Pairs()
    {
        TheoryData<string, string> pairs = new();
        foreach (string first in s_windows)
        {
            foreach (string second in s_windows.Where(name => name != first))
            {
                pairs.Add(first, second);
            }
        }

        return pairs;
    }

    [Fact]
    public void Registry_HoldsTheWindowsInTheOrderTheyAreDrawnIn() =>
        this.Windows.All.Select(window => window.GetType().Name).Should().Equal(s_windows);

    [Theory]
    [MemberData(nameof(Names))]
    public void Open_OneWindow_IsTheCurrentOne(string name)
    {
        Open(_hud, name);

        this.Windows.Current.Should().BeSameAs(Window(_hud, name));
        this.Windows.HasOpen.Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void Open_SecondWindow_ReplacesTheFirstUnlessSettingsStandsAbove(string first, string second)
    {
        Open(_hud, first);
        Open(_hud, second);
        bool both = first == Settings || second == Settings;

        this.Windows.Current.Should().BeSameAs(Window(_hud, Winner(first, second)));
        Window(_hud, second).IsOpen.Should().BeTrue();
        Window(_hud, first).IsOpen.Should().Be(both);

        this.Windows.Step(0.01f);

        this.Windows.Displayed.Should().BeSameAs(this.Windows.Current, "the same window is drawn and takes the wheel");
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void HitTests_TwoOpened_AnswerLikeTheCurrentWindowAlone(string first, string second)
    {
        Open(_hud, first);
        Open(_hud, second);
        string winner = Winner(first, second);
        using HudOverlayRenderer alone = Renderer();
        Open(alone, winner);

        foreach (Vector2 point in Grid())
        {
            _hud.Input.TryHitTestModalCloseButton(point, Width, Height).Should().Be(
                alone.Input.TryHitTestModalCloseButton(point, Width, Height), $"{first}, then {second}, at {point}: {winner} is on top");
            _hud.Input.IsPointInActiveModal(point, Width, Height).Should().Be(
                alone.Input.IsPointInActiveModal(point, Width, Height), $"{first}, then {second}, at {point}: {winner} is on top");
        }
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void RouteWindowClick_TwoOpened_GoesToTheCurrentWindow(string first, string second)
    {
        Open(_hud, first);
        Open(_hud, second);

        bool taken = _hud.Input.RouteWindowClick(
            _world, Substitute.For<IGameplayController>(), Substitute.For<ITraderSession>(), Substitute.For<ISocialSession>(),
            new Vector2(1f, 1f), leftClickPressed: true, Width, Height);

        taken.Should().Be(s_pointerOnly.Contains(Winner(first, second)));
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void CloseAll_TwoOpened_LeavesNoneOpen(string first, string second)
    {
        Open(_hud, first);
        Open(_hud, second);

        this.Windows.CloseAll();

        this.Windows.HasOpen.Should().BeFalse();
        s_windows.Where(name => Window(_hud, name).IsOpen).Should().BeEmpty();
    }

    [Fact]
    public void CloseButtonAndContains_SettingsAndInventory_OnlyTheInventoryHasAWindowCloseButton()
    {
        foreach (string name in new[] { Settings, nameof(PlayerWindow) })
        {
            using HudOverlayRenderer hud = Renderer();
            Open(hud, name);
            bool anyClose = false;
            bool anyInside = false;
            foreach (Vector2 point in Grid())
            {
                anyClose |= hud.Input.TryHitTestModalCloseButton(point, Width, Height);
                anyInside |= hud.Input.IsPointInActiveModal(point, Width, Height);
            }

            anyClose.Should().Be(name != Settings, $"the inventory has the shared frame's close button, settings pages close through their own ({name})");
            anyInside.Should().BeTrue($"{name} covers part of the screen");
        }
    }

    [Fact]
    public void Open_AnotherWindow_PutsAwayWhatTheReplacedOneHeld()
    {
        Open(_hud, nameof(FurnaceWindow));
        _hud.FurnaceWindow.DragSlot = 4;

        Open(_hud, nameof(ForgeWindow));

        _hud.FurnaceWindow.DragSlot.Should().Be(-1);
    }

    [Fact]
    public void OpenOrToggle_Open_ClosesSettingsAndTheWindowUnderIt()
    {
        Open(_hud, nameof(FurnaceWindow));
        _hud.FurnaceWindow.DragSlot = 4;
        Open(_hud, Settings);

        _hud.PlayerWindow.OpenOrToggle(_world, PlayerModalTab.Crafting).Should().BeTrue();

        s_windows.Where(name => Window(_hud, name).IsOpen).Should().Equal(nameof(PlayerWindow));
        _hud.FurnaceWindow.DragSlot.Should().Be(-1);
    }

    [Fact]
    public void OpenOrToggle_ToggleOff_LeavesSettingsAboveOpen()
    {
        _ = _hud.PlayerWindow.OpenOrToggle(_world, PlayerModalTab.Inventory);
        Open(_hud, Settings);

        _hud.PlayerWindow.OpenOrToggle(_world, PlayerModalTab.Inventory).Should().BeTrue();

        this.Windows.Current.Should().BeSameAs(_hud.SettingsWindow);
        _hud.PlayerWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void OpenSettings_ClosesTheRest()
    {
        Open(_hud, nameof(ForgeWindow));

        _hud.OpenSettings();

        s_windows.Where(name => Window(_hud, name).IsOpen).Should().Equal(Settings);
    }

    [Fact]
    public void Displayed_AfterClose_ShowsTheLastViewWhileTheWindowFadesOut()
    {
        FurnaceView furnace = Furnace();
        _hud.FurnaceWindow.Show(furnace);
        this.Windows.Step(1f);

        _hud.FurnaceWindow.Show(null);
        this.Windows.Step(0.01f);

        this.Windows.HasOpen.Should().BeFalse();
        this.Windows.Displayed.Should().BeSameAs(_hud.FurnaceWindow);
        _hud.FurnaceWindow.Furnace.Should().BeNull();
        _hud.FurnaceWindow.Displayed.Should().BeSameAs(furnace);

        this.Windows.Step(10f);
        _hud.FurnaceWindow.Displayed.Should().BeNull("the snapshot is only drawn while the close animation plays");
    }

    [Fact]
    public void Close_TheWindowUnderSettings_LeavesSettingsOpen()
    {
        Open(_hud, nameof(TradeWindow));
        Open(_hud, Settings);

        _hud.TradeWindow.Show(null);

        this.Windows.Current.Should().BeSameAs(_hud.SettingsWindow);
        this.Windows.Close(_hud.SettingsWindow);
        this.Windows.HasOpen.Should().BeFalse();
    }

    private static string Winner(string first, string second) => first == Settings ? first : second;

    private static HudOverlayRenderer Renderer() =>
        new(Substitute.For<IGraphicsDevice>(), string.Empty, Substitute.For<IVectorArtLibrary>(), new HudUiState());

    private static HudWindow Window(HudOverlayRenderer hud, string name) =>
        hud.State.Windows.All.Single(window => window.GetType().Name == name);

    // A window that mirrors the server is opened by what it shows.
    private static void Open(HudOverlayRenderer hud, string name)
    {
        switch (name)
        {
            case nameof(TradeWindow):
                hud.TradeWindow.Show(new TraderView(1UL, TraderKind.None, 0L, DateTimeOffset.UnixEpoch, [], [], [], [], [], [], CanRepair: false));
                break;
            case nameof(RepairWindow):
                hud.RepairWindow.State.Begin(RepairVenue.Blacksmith);
                hud.State.Windows.Open(hud.RepairWindow);
                break;
            case nameof(FurnaceWindow):
                hud.FurnaceWindow.Show(Furnace());
                break;
            case nameof(ChestWindow):
                hud.ChestWindow.Show(new ChestView(0, 0, 27, new ItemSlot[27]));
                break;
            case nameof(GuildVaultWindow):
                hud.GuildVaultWindow.Show(new GuildVaultContents(1, 18, 0L, 0L, 10_000L, 5, new ItemSlot[54], []));
                break;
            case nameof(MailWindow):
                hud.MailWindow.Show(new MailContents(0, 0, [], 20L, 30L, 2, 100_000_000L));
                break;
            case nameof(AuctionWindow):
                hud.AuctionWindow.Show(new AuctionContents(new AuctionTerms(2, 5, 1L, 1L, 100_000_000L, 10), 0, 0, [], [], []));
                break;
            case nameof(PlayerTradeWindow):
                hud.PlayerTradeWindow.Show(new PlayerTradeView(1u, PlayerTradePhase.Open, 2UL, "Partner", 0u, DateTimeOffset.UnixEpoch, false, false, false, false, 0L, 0L, [], []));
                break;
            default:
                hud.State.Windows.Open(Window(hud, name));
                break;
        }
    }

    private static FurnaceView Furnace() => new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0f, 0f, false, DateTimeOffset.UnixEpoch);

    private static IEnumerable<Vector2> Grid()
    {
        for (float y = 4f; y < Height; y += 12f)
        {
            for (float x = 4f; x < Width; x += 12f)
            {
                yield return new Vector2(x, y);
            }
        }
    }
}
